using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace TarjetasPro.Api.Storage;

/// <summary>
/// Fotos que suben los clientes («/uploads/…»). Con <c>Storage:Blob:ConnectionString</c> se guardan en Azure Blob Storage:
/// así una publicación de la API nunca las borra y se entregan directo desde Azure. Sin esa variable (local), se quedan en wwwroot/uploads.
/// La dirección que se guarda en la base sigue siendo «/uploads/nombre.jpg»: la API la manda a Blob si el archivo no está en disco.
/// </summary>
public sealed class UploadStore
{
    private readonly BlobContainerClient? container;
    private readonly ILogger<UploadStore> logger;
    public string LocalDir { get; }

    public UploadStore(IWebHostEnvironment env, IConfiguration config, ILogger<UploadStore> logger)
    {
        this.logger = logger;
        LocalDir = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");
        var cs = config["Storage:Blob:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(cs))
            container = new BlobContainerClient(cs, config["Storage:Blob:Container"] is { Length: > 0 } c ? c : "uploads");
    }

    /// <summary>Hay Blob configurado: las fotos nuevas van allá.</summary>
    public bool Enabled => container is not null;

    /// <summary>Nombre seguro dentro de /uploads (puede llevar una carpeta, como «templates/x.jpg»), o null.</summary>
    public static string? SafeName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 200 || name.Contains("..") || name.StartsWith('/')) return null;
        if (!name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or '.' or '/')) return null;
        return name;
    }

    /// <summary>Nombre dentro de /uploads a partir de una dirección («/uploads/x.jpg», «https://api…/uploads/x.jpg?v=2»).</summary>
    public static string? NameOf(string? url)
    {
        if (url is null) return null;
        var i = url.IndexOf("/uploads/", StringComparison.Ordinal);
        return i < 0 ? null : SafeName(url[(i + "/uploads/".Length)..].Split('?', '#')[0]);
    }

    /// <summary>Dirección pública en Blob (para redirigir), o null sin Blob.</summary>
    public string? BlobUrl(string name) => container is null ? null : container.GetBlobClient(name).Uri.ToString();

    /// <summary>Ruta en disco de una foto que sigue en el servidor, o null si no está.</summary>
    public string? LocalPath(string name) => SafeName(name) is { } n && Path.Combine(LocalDir, n) is var p && File.Exists(p) ? p : null;

    public static string MimeOf(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".svg" => "image/svg+xml",
        _ => "image/jpeg",
    };

    /// <summary>
    /// Sube a Blob el archivo que ImageSniffer acaba de guardar en disco y borra la copia local.
    /// Devuelve false (y deja el archivo en disco) si no hay Blob o si falló: la foto no se pierde.
    /// </summary>
    public async Task<bool> PushAsync(string name, bool deleteLocal = true, CancellationToken ct = default)
    {
        if (container is null || SafeName(name) is null) return false;
        var local = Path.Combine(LocalDir, name);
        if (!File.Exists(local)) return false;
        try
        {
            await using (var fs = File.OpenRead(local))
                await container.GetBlobClient(name).UploadAsync(fs, new BlobUploadOptions
                {
                    // El nombre nunca se reusa (cada foto lleva uno nuevo): el navegador la guarda un año.
                    HttpHeaders = new BlobHttpHeaders { ContentType = MimeOf(name), CacheControl = "public, max-age=31536000, immutable" },
                }, ct);
            if (deleteLocal) File.Delete(local);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo subir {Name} a Blob; se queda en el servidor.", name);
            return false;
        }
    }

    /// <summary>Abre una foto: primero en disco, luego en Blob. Null si no existe.</summary>
    public async Task<Stream?> OpenAsync(string name, CancellationToken ct = default)
    {
        if (SafeName(name) is null) return null;
        var local = Path.Combine(LocalDir, name);
        if (File.Exists(local)) return File.OpenRead(local);
        if (container is null) return null;
        try
        {
            var r = await container.GetBlobClient(name).DownloadStreamingAsync(cancellationToken: ct);
            return r.Value.Content;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 404) { return null; }
    }

    /// <summary>Lee una foto completa si pesa hasta <paramref name="maxBytes"/>; null si no existe o pesa más.</summary>
    public async Task<byte[]?> ReadAsync(string name, long maxBytes, CancellationToken ct = default)
    {
        await using var s = await OpenAsync(name, ct);
        if (s is null) return null;
        using var ms = new MemoryStream();
        var buf = new byte[81920];
        int n;
        while ((n = await s.ReadAsync(buf, ct)) > 0)
        {
            if (ms.Length + n > maxBytes) return null;
            ms.Write(buf, 0, n);
        }
        return ms.ToArray();
    }

    /// <summary>Borra una foto en disco y en Blob (lo que no exista se ignora).</summary>
    public async Task DeleteAsync(string name, CancellationToken ct = default)
    {
        if (SafeName(name) is null) return;
        try { File.Delete(Path.Combine(LocalDir, name)); } catch { /* no crítico */ }
        if (container is null) return;
        try { await container.GetBlobClient(name).DeleteIfExistsAsync(cancellationToken: ct); }
        catch (Exception ex) { logger.LogWarning(ex, "No se pudo borrar {Name} de Blob.", name); }
    }

    /// <summary>
    /// Al arrancar: copia a Blob las fotos que sigan en disco (las de antes de Blob). No borra las locales;
    /// la siguiente publicación las limpia y desde entonces se sirven desde Blob. Se puede repetir sin problema.
    /// </summary>
    public async Task<int> SyncLocalAsync(CancellationToken ct)
    {
        if (container is null || !Directory.Exists(LocalDir)) return 0;
        var copied = 0;
        foreach (var path in Directory.EnumerateFiles(LocalDir, "*", SearchOption.AllDirectories))
        {
            ct.ThrowIfCancellationRequested();
            var name = Path.GetRelativePath(LocalDir, path).Replace('\\', '/');
            if (SafeName(name) is null) continue;
            var blob = container.GetBlobClient(name);
            if (await blob.ExistsAsync(ct)) continue;
            if (await PushAsync(name, deleteLocal: false, ct)) copied++;
        }
        return copied;
    }
}

/// <summary>Copia a Blob, en segundo plano, las fotos que quedaron en disco de antes.</summary>
public sealed class UploadSyncService(UploadStore store, ILogger<UploadSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!store.Enabled) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(20), ct); // que la API arranque primero
            var n = await store.SyncLocalAsync(ct);
            if (n > 0) logger.LogInformation("Se copiaron {Count} fotos del servidor a Blob.", n);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogWarning(ex, "No se pudieron copiar las fotos del servidor a Blob."); }
    }
}
