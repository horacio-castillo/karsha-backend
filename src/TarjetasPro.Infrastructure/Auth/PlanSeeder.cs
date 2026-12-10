using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>Crea los planes de Tarjetas la primera vez, tomando los precios de la configuración. Después manda la base de datos.</summary>
public static class PlanSeeder
{
    public static async Task SeedAsync(AppDbContext db, PaymentOptions opt)
    {
        if (!await db.ProductSettings.AnyAsync(x => x.Key == Products.Cards))
            db.ProductSettings.Add(new ProductSetting { Key = Products.Cards, Name = "Tarjetas digitales", Description = "Tarjeta de presentación con enlace y QR", SortOrder = 1 });
        if (!await db.ProductSettings.AnyAsync(x => x.Key == Products.Invitations))
            db.ProductSettings.Add(new ProductSetting { Key = Products.Invitations, Name = "Invitaciones", Description = "XV años, bodas, bautizos y más", SortOrder = 2, PerEvent = true });
        if (!await db.ProductSettings.AnyAsync(x => x.Key == Products.Menu))
            db.ProductSettings.Add(new ProductSetting { Key = Products.Menu, Name = "Menú digital", Description = "Menú de tu restaurante con enlace y QR", SortOrder = 3, SellsMonthly = true });
        if (!await db.ProductSettings.AnyAsync(x => x.Key == Products.Catalog))
            db.ProductSettings.Add(new ProductSetting { Key = Products.Catalog, Name = "Catálogo en línea", Description = "Tus productos con precios, QR y pedidos por WhatsApp", SortOrder = 4, SellsMonthly = true });
        // Extras de invitación: pago único por invitación. No sale en páginas públicas; el Admin cambia precios y enciende el álbum cuando esté listo.
        if (!await db.ProductSettings.AnyAsync(x => x.Key == InvitationExtras.Product))
            db.ProductSettings.Add(new ProductSetting { Key = InvitationExtras.Product, Name = "Extras de invitación", Description = "Mesa de regalos y álbum digital, pago único por invitación", SortOrder = 5 });
        var haveExtras = await db.PlanSettings.Where(p => p.Product == InvitationExtras.Product).Select(p => p.Code).ToListAsync();
        if (!haveExtras.Contains(InvitationExtras.Gifts))
            db.PlanSettings.Add(new PlanSetting { Product = InvitationExtras.Product, Code = InvitationExtras.Gifts, Plan = null, Name = "Mesa de regalos", Tagline = "Incluida en Pro y Premium", PriceCents = 14900, Months = 12, SortOrder = 1,
                Features = "Regalos que se apartan sin repetirse\nFondos con barra de avance\nEnlaces a tu mesa de Liverpool o Amazon" });
        if (!haveExtras.Contains(InvitationExtras.Album))
            db.PlanSettings.Add(new PlanSetting { Product = InvitationExtras.Product, Code = InvitationExtras.Album, Plan = null, Name = "Álbum digital", Tagline = "Muy pronto", PriceCents = 29900, Months = 12, SortOrder = 2, IsActive = false,
                Features = "QR para que tus invitados suban fotos\nTú apruebas cada foto\nTu Wrapped con canción para compartir" });
        var have = await db.PlanSettings.Where(p => p.Product == Products.Cards).Select(p => p.Code).ToListAsync();
        void Add(CardPlan plan, int order, string tagline, bool star, params string[] features)
        {
            var code = plan.ToString().ToLowerInvariant();
            if (have.Contains(code)) return;
            db.PlanSettings.Add(new PlanSetting
            {
                Product = Products.Cards, Code = code, Plan = plan, Name = plan.ToString(), Tagline = tagline,
                PriceCents = opt.Prices.For(plan), Features = string.Join('\n', features), IsHighlighted = star, SortOrder = order,
            });
        }
        Add(CardPlan.Sencilla, 1, "Para empezar", false, "Plantilla prediseñada", "Tus datos, WhatsApp y redes", "Enlace propio y código QR");
        Add(CardPlan.Media, 2, "Hazla tuya", true, "Todo lo de Sencilla", "Colores y tipografía a tu gusto", "Fondo de color o imagen", "Muestra, oculta y ordena secciones");
        Add(CardPlan.Pro, 3, "Para destacar", false, "Todo lo de Media", "Galería de fotos y video", "Estadísticas detalladas: visitas y clics");
        Add(CardPlan.ProMax, 4, "Diseña tú mismo", false, "Todo lo de Pro", "Editor libre tipo Canva: arrastra textos, fotos, botones y formas", "Capas, alineación y deshacer", "Tu tarjeta como tú la imaginas");
        // Menú digital: mismos niveles técnicos que Tarjetas. Los precios iniciales son un punto de partida: se ajustan en Admin → Productos y planes.
        var haveMenu = await db.PlanSettings.Where(p => p.Product == Products.Menu).Select(p => p.Code).ToListAsync();
        void AddMenu(CardPlan plan, int order, string tagline, bool star, params string[] features)
        {
            var code = plan.ToString().ToLowerInvariant();
            if (haveMenu.Contains(code)) return;
            db.PlanSettings.Add(new PlanSetting
            {
                Product = Products.Menu, Code = code, Plan = plan, Name = plan.ToString(), Tagline = tagline,
                PriceCents = opt.Prices.For(plan), Features = string.Join('\n', features), IsHighlighted = star, SortOrder = order,
            });
        }
        AddMenu(CardPlan.Sencilla, 1, "Tu menú en línea", false, "Menú con platillos y precios", "Enlace propio y código QR", "Botón para pedir por WhatsApp");
        AddMenu(CardPlan.Media, 2, "Con tu estilo", true, "Todo lo de Sencilla", "Colores y tipografía de tu marca", "Fondo de color o imagen");
        AddMenu(CardPlan.Pro, 3, "Para destacar", false, "Todo lo de Media", "Galería de fotos y video", "Estadísticas de visitas y clics");
        AddMenu(CardPlan.ProMax, 4, "Diseña tú mismo", false, "Todo lo de Pro", "Editor libre tipo Canva: arrastra platillos, fotos, precios y formas", "Capas, alineación y deshacer");
        var haveCat = await db.PlanSettings.Where(p => p.Product == Products.Catalog).Select(p => p.Code).ToListAsync();
        void AddCat(CardPlan plan, int order, string tagline, bool star, params string[] features)
        {
            var code = plan.ToString().ToLowerInvariant();
            if (haveCat.Contains(code)) return;
            db.PlanSettings.Add(new PlanSetting
            {
                Product = Products.Catalog, Code = code, Plan = plan, Name = plan.ToString(), Tagline = tagline,
                PriceCents = opt.Prices.For(plan), Features = string.Join('\n', features), IsHighlighted = star, SortOrder = order,
            });
        }
        AddCat(CardPlan.Sencilla, 1, "Tu catálogo en línea", false, "Hasta 30 productos con foto y precio", "Enlace propio y código QR", "Botón para pedir por WhatsApp");
        AddCat(CardPlan.Media, 2, "Con tu estilo", true, "Todo lo de Sencilla", "Hasta 60 productos", "Colores y tipografía de tu marca", "Fondo de color o imagen");
        AddCat(CardPlan.Pro, 3, "Para destacar", false, "Todo lo de Media", "Hasta 100 productos", "Ficha de cada producto con hasta 5 fotos y descripción completa", "Galería de fotos y video", "Estadísticas de visitas y clics");
        AddCat(CardPlan.ProMax, 4, "Diseña tú mismo", false, "Todo lo de Pro", "Editor libre tipo Canva: arrastra productos, fotos, precios y botones", "Hasta 100 productos");
        // Invitaciones: tres niveles que se distinguen por cuántos invitados admiten (el límite vive en InvitationPlans). Los precios se ajustan en Admin → Productos y planes.
        var haveInv = await db.PlanSettings.Where(p => p.Product == Products.Invitations).Select(p => p.Code).ToListAsync();
        // Una invitación se paga una sola vez por evento: $299, $499 y $799 (la migración InvitationPrices pone los mismos).
        // Premium (ProMax): el más caro, con los diseños premium; se agrega solo a las bases que ya tenían los otros tres.
        static int InvitationPrice(CardPlan plan) => plan switch { CardPlan.Sencilla => 29900, CardPlan.Media => 49900, CardPlan.Pro => 79900, _ => 119900 };
        void AddInv(CardPlan plan, int order, string tagline, bool star, params string[] features)
        {
            var code = plan.ToString().ToLowerInvariant();
            if (haveInv.Contains(code)) return;
            db.PlanSettings.Add(new PlanSetting
            {
                Product = Products.Invitations, Code = code, Plan = plan, Name = plan == InvitationPlans.Premium ? "Premium" : plan.ToString(), Tagline = tagline,
                PriceCents = InvitationPrice(plan), Features = string.Join('\n', features), IsHighlighted = star, SortOrder = order,
            });
        }
        AddInv(CardPlan.Sencilla, 1, "Para eventos pequeños", false, $"Hasta {InvitationPlans.GuestLimit(CardPlan.Sencilla)} invitados", "Enlace personal para cada invitado", "Confirmación por WhatsApp y panel de respuestas");
        AddInv(CardPlan.Media, 2, "Para eventos medianos", true, "Todo lo de Sencilla", $"Hasta {InvitationPlans.GuestLimit(CardPlan.Media)} invitados");
        AddInv(CardPlan.Pro, 3, "Para eventos grandes", false, "Todo lo de Media", $"Hasta {InvitationPlans.GuestLimit(CardPlan.Pro)} invitados", "Diseño libre en el lienzo: arrastra textos, fotos, botones y formas");
        AddInv(InvitationPlans.Premium, 4, "Diseños de autor", false, "Todo lo de Pro", "Diseños premium: sobre que se abre, ilustraciones y adornos en cada sección", "Pantalla de bienvenida con música", "La invitación más elegante para tu evento");
        await db.SaveChangesAsync();
    }
}
