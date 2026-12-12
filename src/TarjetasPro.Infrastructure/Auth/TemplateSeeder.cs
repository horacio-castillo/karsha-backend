using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Auth;

public static class TemplateSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (!await db.TemplateCategories.AnyAsync())
        {
            db.TemplateCategories.AddRange(TarjetasPro.Domain.Cards.TemplateCategories.All
                .Select((name, i) => new TarjetasPro.Domain.Entities.TemplateCategory { Name = name, SortOrder = i }));
            await db.SaveChangesAsync();
        }
        else
        {
            // Bases ya sembradas: solo agrega los giros nuevos del catálogo, sin tocar los que el admin editó.
            var names = (await db.TemplateCategories.Select(c => c.Name).ToListAsync()).ToHashSet();
            var next = await db.TemplateCategories.MaxAsync(c => c.SortOrder) + 1;
            foreach (var name in TarjetasPro.Domain.Cards.TemplateCategories.All.Where(n => !names.Contains(n)))
                db.TemplateCategories.Add(new TarjetasPro.Domain.Entities.TemplateCategory { Name = name, SortOrder = next++ });
            await db.SaveChangesAsync();
        }

        var existingRows = await db.Templates.ToListAsync();
        var existing = existingRows.Select(t => t.Code).ToHashSet();

        const string customHtml = """
            <div class="page">
              {{#imagen}}<img class="bgimg" src="{{imagen}}" alt="">{{/imagen}}
              <div class="shade"></div>
              <div class="content">
                {{#nombre}}<h1>{{nombre}}</h1>{{/nombre}}
                {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
                {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
                {{#eslogan}}<p class="company">{{eslogan}}</p>{{/eslogan}}
                {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
                <div class="actions">
                  {{#whatsapp}}<a class="btn wa" href="https://wa.me/{{whatsapp}}">WhatsApp</a>{{/whatsapp}}
                  {{#whatsapp2}}<a class="btn wa" href="https://wa.me/{{whatsapp2}}">WhatsApp 2</a>{{/whatsapp2}}
                  {{#telefono}}<a class="btn" href="tel:{{telefono}}">Llamar</a>{{/telefono}}
                  {{#email}}<a class="btn" href="mailto:{{email}}">Correo</a>{{/email}}
                  {{#web}}<a class="btn" href="{{web}}">Sitio web</a>{{/web}}
                  {{#facebook}}<a class="btn" href="{{facebook}}">Facebook</a>{{/facebook}}
                  {{#instagram}}<a class="btn" href="{{instagram}}">Instagram</a>{{/instagram}}
                  {{#tiktok}}<a class="btn" href="{{tiktok}}">TikTok</a>{{/tiktok}}
                  {{#linkedin}}<a class="btn" href="{{linkedin}}">LinkedIn</a>{{/linkedin}}
                </div>
                {{#has_servicios}}<ul class="svc">{{#servicios}}<li>{{.}}</li>{{/servicios}}</ul>{{/has_servicios}}
                {{#ubicacion}}<p class="info">📍 {{ubicacion}}{{#mapa}} · <a href="{{mapa}}">Ver mapa</a>{{/mapa}}</p>{{/ubicacion}}
                {{#horarios}}<p class="info">🕒<br>{{horarios}}</p>{{/horarios}}
              </div>
            </div>
            """;
        const string customCss = """
            *{box-sizing:border-box}body{margin:0;background:#111827;font-family:system-ui,sans-serif;color:#fff}
            .page{position:relative;width:100%;max-width:480px;min-height:100vh;margin:0 auto;overflow:hidden;background:#1f2937}
            .bgimg{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;z-index:0}
            .shade{position:absolute;inset:0;z-index:0;background:linear-gradient(rgba(0,0,0,.35),rgba(0,0,0,.6))}
            .content{position:relative;z-index:1;min-height:100vh;display:flex;flex-direction:column;justify-content:center;padding:40px 24px;text-align:center;text-shadow:0 1px 6px rgba(0,0,0,.6)}
            h1{margin:0 0 6px;font-size:2rem}.role{margin:0;font-weight:600;color:#fde68a}.company{margin:2px 0 0;opacity:.9}
            .bio{margin:16px 0;line-height:1.5}.actions{display:grid;gap:10px;margin:18px 0}
            .btn{display:block;padding:12px;border-radius:12px;background:rgba(255,255,255,.2);border:1px solid rgba(255,255,255,.55);backdrop-filter:blur(4px);color:#fff;text-decoration:none;font-weight:600;text-shadow:none}
            .btn.wa{background:#16a34a;border-color:#16a34a}
            .svc{list-style:none;margin:12px 0;padding:0;text-align:left}.svc li{padding:6px 0;border-bottom:1px solid rgba(255,255,255,.3)}
            .info{font-size:.95rem;line-height:1.5}.info a{color:#fde68a}
            """;

        var all = new[]
        {
            Make("Custom (tu propia imagen)", "custom-foto", "Tu imagen de fondo con los datos que elijas encima.", "General", "", customHtml, customCss),
        };
        if (existingRows.FirstOrDefault(t => t.Code == "custom-foto") is { } custom)
        {
            custom.Html = all[0].Html; custom.Css = all[0].Css; custom.FieldKeys = all[0].FieldKeys; custom.UpdatedAt = DateTime.UtcNow;
        }
        // Las plantillas por giro y Clásica / Moderna / Pediatra / Técnico ya no existen: los diseños están en la galería
        // (ProfessionThemes.Designs.cs) y la base de «arma la tuya en blanco» en ProfessionThemes.SeedBuilderAsync.
        db.Templates.AddRange(all.Where(t => !existing.Contains(t.Code)));
        await db.SaveChangesAsync();
    }

    private static Template Make(string name, string code, string desc, string category, string profession,
        string html, string css) => new()
    {
        Name = name,
        Code = code,
        Description = desc,
        Category = category,
        Profession = profession,
        Html = html,
        Css = css,
        FieldKeys = string.Join(',', TemplateRenderer.ExtractFields(html)),
    };
}
