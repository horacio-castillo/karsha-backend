using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure;

namespace TarjetasPro.Api.Costs;

public record CostLine(string Name, decimal Cost);
public record CostBudget(string Name, decimal Amount, decimal Spent, decimal? Forecast);
public record CostSummary(bool Configured, DateTime? UpdatedAt, string Currency, decimal MonthTotal, IReadOnlyList<CostLine> Services,
    decimal? LastMonthTotal, IReadOnlyList<CostBudget> Budgets, string? Error);
public record CostMonth(DateOnly Month, string Service, decimal Cost, bool Closed);
public record CostHistory(bool Configured, DateTime? UpdatedAt, string Currency, IReadOnlyList<CostMonth> Months, string? Error);

/// <summary>
/// Gasto de Azure para Admin (solo lectura). En Azure la API entra con su identidad administrada, que solo tiene el permiso
/// «Cost Management Reader» (ver costos, no cambiar nada); en local usa tu «az login». Azure limita las consultas: se guarda
/// el resultado y se vuelve a preguntar cada 6 horas.
/// Configuración: <c>Costs:SubscriptionId</c> (sin ella la sección dice que no está configurada).
/// </summary>
public sealed class AzureCostService(IConfiguration config, IHttpClientFactory http, IWebHostEnvironment env, IServiceScopeFactory scopes, ILogger<AzureCostService> logger)
{
    private static readonly TimeSpan Fresh = TimeSpan.FromHours(6);
    private const string Arm = "https://management.azure.com";
    private readonly SemaphoreSlim gate = new(1, 1);
    // En local, tu «az login»; en Azure, la identidad administrada de la API (sin contraseñas guardadas).
    private readonly TokenCredential credential = env.IsDevelopment()
        ? new AzureCliCredential(new AzureCliCredentialOptions { ProcessTimeout = TimeSpan.FromSeconds(30) })
        : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned);
    private CostSummary? cached;
    private (DateTime At, string Currency)? history;

    private string? Subscription => config["Costs:SubscriptionId"] is { Length: > 0 } s ? s : null;

    public async Task<CostSummary> GetAsync(bool refresh, CancellationToken ct)
    {
        if (Subscription is not { } sub) return Empty(false, null);
        if (!refresh && cached is { UpdatedAt: { } at } && DateTime.UtcNow - at < Fresh) return cached;
        await gate.WaitAsync(ct);
        try
        {
            if (!refresh && cached is { UpdatedAt: { } at2 } && DateTime.UtcNow - at2 < Fresh) return cached;
            var client = await ClientAsync(ct);

            var month = await QueryAsync(client, sub, "MonthToDate", groupByService: true, ct);
            var first = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var last = await QueryAsync(client, sub, "Custom", groupByService: false, ct, first.AddMonths(-1), first.AddSeconds(-1));
            var budgets = await BudgetsAsync(client, sub, ct);
            var currency = month.Currency ?? last.Currency ?? "USD";
            var services = month.Lines.Where(l => l.Cost >= 0.005m).OrderByDescending(l => l.Cost).ToList();
            cached = new CostSummary(true, DateTime.UtcNow, currency, month.Lines.Sum(l => l.Cost), services.Select(l => new CostLine(l.Name, l.Cost)).ToList(),
                last.Lines.Sum(l => l.Cost), budgets, null);
            return cached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudo leer el gasto de Azure.");
            var msg = ErrorText(ex);
            // Si había un dato anterior, se sigue mostrando con el aviso.
            return cached is null ? Empty(true, msg) : cached with { Error = msg };
        }
        finally { gate.Release(); }
    }

    private static string ErrorText(Exception ex) => ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests }
                ? "Azure pidió esperar (demasiadas consultas). Vuelve a intentar en unos minutos."
                : ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized }
                    ? "La API no tiene permiso para leer costos (falta el rol «Cost Management Reader»)."
                    : ex is AuthenticationFailedException or CredentialUnavailableException
                        ? "La API no pudo identificarse con Azure (identidad administrada o «az login»)."
                        : "No se pudo leer el gasto de Azure en este momento.";

    /// <summary>
    /// Gasto por mes y por servicio desde que hay datos. Todo se guarda en la base (Azure solo deja consultar un año atrás):
    /// los meses cerrados quedan fijos y el mes en curso se actualiza cada 6 horas; si Azure no responde, se ve el último dato.
    /// </summary>
    public async Task<CostHistory> HistoryAsync(bool refresh, CancellationToken ct)
    {
        string? error = null;
        if (Subscription is { } sub && (refresh || history is not { } h || DateTime.UtcNow - h.At >= Fresh))
        {
            await gate.WaitAsync(ct);
            try
            {
                if (refresh || history is not { } h2 || DateTime.UtcNow - h2.At >= Fresh)
                {
                    var client = await ClientAsync(ct);
                    var now = DateTime.UtcNow;
                    var first = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                    var q = await QueryAsync(client, sub, "Custom", groupByService: true, ct, first.AddMonths(-11), now, monthly: true);
                    await SaveAsync(q.Lines.Where(l => l.Month is not null).ToList(), q.Currency ?? "USD", ct);
                    history = (now, q.Currency ?? "USD");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "No se pudo leer el histórico de Azure.");
                error = ErrorText(ex);
            }
            finally { gate.Release(); }
        }

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.AzureCostMonths.AsNoTracking().OrderBy(m => m.Month).ToListAsync(ct);
        var today = DateTime.UtcNow;
        var current = new DateOnly(today.Year, today.Month, 1);
        var months = saved.Select(m => new CostMonth(m.Month, m.Service, Math.Round(m.Cost, 2), m.Month < current)).ToList();
        var currency = history?.Currency ?? saved.FirstOrDefault()?.Currency ?? "USD";
        return new CostHistory(Subscription is not null, history?.At, currency, months, error);
    }

    /// <summary>Guarda o corrige cada mes por servicio (Azure puede ajustar centavos días después del cierre).</summary>
    private async Task SaveAsync(List<Row> rows, string currency, CancellationToken ct)
    {
        if (rows.Count == 0) return;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var months = rows.Select(r => r.Month!.Value).Distinct().ToList();
        var existing = await db.AzureCostMonths.Where(m => months.Contains(m.Month)).ToListAsync(ct);
        foreach (var g in rows.GroupBy(r => (r.Month!.Value, Name: r.Name.Length > AzureCostMonth.ServiceMax ? r.Name[..AzureCostMonth.ServiceMax] : r.Name)))
        {
            var cost = g.Sum(r => r.Cost);
            var row = existing.FirstOrDefault(m => m.Month == g.Key.Value && m.Service == g.Key.Name);
            if (row is null) db.AzureCostMonths.Add(new AzureCostMonth { Month = g.Key.Value, Service = g.Key.Name, Cost = cost, Currency = currency });
            else if (row.Cost != cost) { row.Cost = cost; row.Currency = currency; row.UpdatedAt = DateTime.UtcNow; }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<HttpClient> ClientAsync(CancellationToken ct)
    {
        var client = http.CreateClient(nameof(AzureCostService));
        var token = await credential.GetTokenAsync(new TokenRequestContext([Arm + "/.default"]), ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private static CostSummary Empty(bool configured, string? error) =>
        new(configured, null, "USD", 0, [], null, [], error);

    private record Row(DateOnly? Month, string Name, decimal Cost);
    private record Query(string? Currency, List<Row> Lines);

    private static async Task<Query> QueryAsync(HttpClient client, string sub, string timeframe, bool groupByService, CancellationToken ct, DateTime? from = null, DateTime? to = null, bool monthly = false)
    {
        var dataset = new Dictionary<string, object>
        {
            ["granularity"] = monthly ? "Monthly" : "None",
            ["aggregation"] = new { totalCost = new { name = "Cost", function = "Sum" } },
        };
        if (groupByService) dataset["grouping"] = new[] { new { type = "Dimension", name = "ServiceName" } };
        var json = from is { } f && to is { } t
            ? JsonSerializer.Serialize(new { type = "ActualCost", timeframe, timePeriod = new { from = f.ToString("o"), to = t.ToString("o") }, dataset })
            : JsonSerializer.Serialize(new { type = "ActualCost", timeframe, dataset });
        var url = $"{Arm}/subscriptions/{sub}/providers/Microsoft.CostManagement/query?api-version=2023-03-01";
        var res = await client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), ct);
        // Azure limita las consultas por minuto: si pide esperar poco, se espera y se intenta una vez más.
        if (res.StatusCode == HttpStatusCode.TooManyRequests && RetryAfter(res) is { } wait && wait <= TimeSpan.FromSeconds(30))
        {
            res.Dispose();
            await Task.Delay(wait, ct);
            res = await client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), ct);
        }
        using var _ = res;
        if (!res.IsSuccessStatusCode)
        {
            var detail = await res.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Cost query {res.StatusCode}: {detail[..Math.Min(400, detail.Length)]}", null, res.StatusCode);
        }
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var props = doc.RootElement.GetProperty("properties");
        var cols = props.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("name").GetString() ?? "").ToList();
        int iCost = cols.FindIndex(c => c is "totalCost" or "Cost" or "PreTaxCost"), iSvc = cols.IndexOf("ServiceName"), iCur = cols.IndexOf("Currency"),
            iDate = cols.FindIndex(c => c is "BillingMonth" or "UsageDate");
        string? currency = null;
        var lines = new List<Row>();
        foreach (var row in props.GetProperty("rows").EnumerateArray())
        {
            var r = row.EnumerateArray().ToList();
            var cost = iCost >= 0 && r[iCost].ValueKind == JsonValueKind.Number ? r[iCost].GetDecimal() : 0;
            if (iCur >= 0) currency ??= r[iCur].GetString();
            var name = iSvc >= 0 ? NiceName(r[iSvc].GetString()) : "Total";
            lines.Add(new Row(iDate >= 0 ? MonthOf(r[iDate]) : null, name, monthly ? Math.Round(cost, 4) : Math.Round(cost, 2)));
        }
        return new Query(currency, lines);
    }

    /// <summary>Mes de una fila: «BillingMonth» llega como texto ISO y «UsageDate» como número 20261101.</summary>
    private static DateOnly? MonthOf(JsonElement v)
    {
        if (v.ValueKind == JsonValueKind.String && DateTime.TryParse(v.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var d))
            return new DateOnly(d.Year, d.Month, 1);
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && n > 19000101)
            return new DateOnly(n / 10000, n / 100 % 100, 1);
        return null;
    }

    private static TimeSpan? RetryAfter(HttpResponseMessage res)
    {
        if (res.Headers.RetryAfter?.Delta is { } d) return d;
        foreach (var h in res.Headers)
            if (h.Key.EndsWith("retry-after", StringComparison.OrdinalIgnoreCase) && int.TryParse(h.Value.FirstOrDefault(), out var secs))
                return TimeSpan.FromSeconds(secs);
        return null;
    }

    private static async Task<List<CostBudget>> BudgetsAsync(HttpClient client, string sub, CancellationToken ct)
    {
        using var res = await client.GetAsync($"{Arm}/subscriptions/{sub}/providers/Microsoft.Consumption/budgets?api-version=2023-05-01", ct);
        if (!res.IsSuccessStatusCode) return [];
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var list = new List<CostBudget>();
        foreach (var b in doc.RootElement.GetProperty("value").EnumerateArray())
        {
            var p = b.GetProperty("properties");
            decimal? forecast = p.TryGetProperty("forecastSpend", out var f) && f.ValueKind == JsonValueKind.Object ? f.GetProperty("amount").GetDecimal() : null;
            var spent = p.TryGetProperty("currentSpend", out var c) && c.ValueKind == JsonValueKind.Object ? c.GetProperty("amount").GetDecimal() : 0;
            list.Add(new CostBudget(b.GetProperty("name").GetString() ?? "", p.GetProperty("amount").GetDecimal(), Math.Round(spent, 2), forecast is { } fc ? Math.Round(fc, 2) : null));
        }
        return list;
    }

    /// <summary>Nombres de servicio de Azure en palabras de KARSHA.</summary>
    private static string NiceName(string? s) => s switch
    {
        "Azure App Service" => "API (App Service)",
        "SQL Database" => "Base de datos (SQL)",
        "Storage" => "Fotos (Blob Storage)",
        "Azure DNS" => "Dominio (DNS)",
        "Bandwidth" => "Datos de salida",
        "Static Web Apps" => "Web (Static Web Apps)",
        null or "" => "Otros",
        _ => s,
    };
}
