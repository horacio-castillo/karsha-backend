using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Identity;

namespace TarjetasPro.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Template> Templates => Set<Template>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<CardVisit> CardVisits => Set<CardVisit>();
    public DbSet<LoginEvent> LoginEvents => Set<LoginEvent>();
    public DbSet<SiteVisit> SiteVisits => Set<SiteVisit>();
    public DbSet<CardClick> CardClicks => Set<CardClick>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<TemplateCategory> TemplateCategories => Set<TemplateCategory>();
    public DbSet<PlanPromotion> PlanPromotions => Set<PlanPromotion>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<PlanSetting> PlanSettings => Set<PlanSetting>();
    public DbSet<ProductSetting> ProductSettings => Set<ProductSetting>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<GiftClaim> GiftClaims => Set<GiftClaim>();
    public DbSet<InvitationExtra> InvitationExtras => Set<InvitationExtra>();
    public DbSet<AlbumPhoto> AlbumPhotos => Set<AlbumPhoto>();
    public DbSet<Wrapped> Wrappeds => Set<Wrapped>();
    public DbSet<Testimonial> Testimonials => Set<Testimonial>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ErrorLog> ErrorLogs => Set<ErrorLog>();
    public DbSet<AzureCostMonth> AzureCostMonths => Set<AzureCostMonth>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AuditLog>(e =>
        {
            e.Property(a => a.ActorName).HasMaxLength(150);
            e.Property(a => a.Area).HasMaxLength(30);
            e.Property(a => a.Action).HasMaxLength(200);
            e.Property(a => a.Target).HasMaxLength(200);
            e.Property(a => a.Detail).HasMaxLength(500);
            e.Property(a => a.Ip).HasMaxLength(45);
            e.HasIndex(a => a.At);
        });
        builder.Entity<AzureCostMonth>(e =>
        {
            e.Property(x => x.Service).HasMaxLength(AzureCostMonth.ServiceMax);
            e.Property(x => x.Currency).HasMaxLength(8);
            e.Property(x => x.Cost).HasPrecision(18, 4);
            e.HasIndex(x => new { x.Month, x.Service }).IsUnique();
        });
        builder.Entity<ErrorLog>(e =>
        {
            e.Property(x => x.Fingerprint).HasMaxLength(40);
            e.Property(x => x.Source).HasMaxLength(10);
            e.Property(x => x.Message).HasMaxLength(1000);
            e.Property(x => x.Stack).HasMaxLength(8000);
            e.Property(x => x.Path).HasMaxLength(300);
            e.Property(x => x.Method).HasMaxLength(10);
            e.Property(x => x.UserAgent).HasMaxLength(300);
            e.HasIndex(x => x.Fingerprint).IsUnique();
            e.HasIndex(x => x.LastAt);
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(150);
            e.Property(u => u.AvatarUrl).HasMaxLength(500);
            e.Property(u => u.IsActive).HasDefaultValue(true);
        });

        builder.Entity<TemplateCategory>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<Template>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(100).IsRequired();
            e.Property(t => t.Product).HasMaxLength(30).IsRequired().HasDefaultValue(Products.Cards);
            e.Property(t => t.Code).HasMaxLength(40).IsRequired();
            e.HasIndex(t => t.Code).IsUnique();
            e.Property(t => t.Description).HasMaxLength(300);
            e.Property(t => t.Category).HasMaxLength(50).IsRequired().HasDefaultValue("General");
            e.Property(t => t.Profession).HasMaxLength(80).HasDefaultValue("");
            e.HasIndex(t => t.Category);
            e.HasIndex(t => t.Product);
            e.Property(t => t.FieldKeys).HasMaxLength(500);
        });

        builder.Entity<Card>(e =>
        {
            e.Property(c => c.Product).HasMaxLength(30).IsRequired().HasDefaultValue(Products.Cards);
            e.Property(c => c.Title).HasMaxLength(100).IsRequired();
            e.Property(c => c.Slug).HasMaxLength(30).IsRequired();
            e.HasIndex(c => c.Slug).IsUnique();
            e.HasIndex(c => c.UserId);
            e.HasQueryFilter(c => !c.IsDeleted);
            e.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Plan).HasConversion<string>().HasMaxLength(20).HasDefaultValue(CardPlan.Sencilla);
            e.Property(c => c.ThemeJson).HasDefaultValue("{}");
            e.Property(c => c.GalleryJson).HasDefaultValue("[]");
            e.Property(c => c.VideoUrl).HasMaxLength(300);
            e.HasOne(c => c.Template).WithMany().HasForeignKey(c => c.TemplateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PlanPromotion>(e =>
        {
            e.Property(p => p.Plan).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.Product).HasMaxLength(30).HasDefaultValue(Products.Cards);
            e.HasIndex(p => new { p.Product, p.Plan }).IsUnique();
            e.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.Label).HasMaxLength(60);
        });

        builder.Entity<AppSetting>(e =>
        {
            e.HasKey(a => a.Key);
            e.Property(a => a.Key).HasMaxLength(60);
            e.Property(a => a.Value).HasMaxLength(2000); // cabe el token de Drive cifrado
        });

        builder.Entity<ProductSetting>(e =>
        {
            e.Property(p => p.Key).HasMaxLength(30).IsRequired();
            e.HasIndex(p => p.Key).IsUnique();
            e.Property(p => p.Name).HasMaxLength(60).IsRequired();
            e.Property(p => p.Description).HasMaxLength(200);
        });

        builder.Entity<PlanSetting>(e =>
        {
            e.Property(p => p.Product).HasMaxLength(30).IsRequired();
            e.Property(p => p.Code).HasMaxLength(30).IsRequired();
            e.HasIndex(p => new { p.Product, p.Code }).IsUnique();
            e.Property(p => p.Plan).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.Name).HasMaxLength(40).IsRequired();
            e.Property(p => p.Tagline).HasMaxLength(80);
            e.Property(p => p.Features).HasMaxLength(1200);
        });

        builder.Entity<Coupon>(e =>
        {
            e.Property(c => c.Code).HasMaxLength(30).IsRequired();
            e.HasIndex(c => c.Code).IsUnique();
            e.Property(c => c.Plan).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Product).HasMaxLength(30);
            e.Property(c => c.Note).HasMaxLength(120);
        });

        builder.Entity<Payment>(e =>
        {
            e.Property(p => p.CouponCode).HasMaxLength(30);
            e.Property(p => p.Product).HasMaxLength(30).IsRequired().HasDefaultValue(Products.Cards);
            e.Property(p => p.Provider).HasMaxLength(20).IsRequired();
            e.Property(p => p.ProviderSessionId).HasMaxLength(200);
            e.HasIndex(p => p.ProviderSessionId).IsUnique();
            e.Property(p => p.Currency).HasMaxLength(3).IsRequired();
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(p => new { p.CardId, p.Status });
            e.HasIndex(p => p.UserId);
            e.HasIndex(p => p.ReceiptNumber).IsUnique().HasFilter("[ReceiptNumber] IS NOT NULL");
            e.Property(p => p.CardTitle).HasMaxLength(100);
            e.Property(p => p.Extra).HasMaxLength(20);
            e.Property(p => p.Plan).HasConversion<string>().HasMaxLength(20).HasDefaultValue(CardPlan.Sencilla);
        });

        builder.Entity<CardVisit>(e =>
        {
            e.HasIndex(v => new { v.CardId, v.VisitedAt });
            e.HasIndex(v => v.VisitedAt);
            e.Property(v => v.Ip).HasMaxLength(45);
            e.Property(v => v.Source).HasMaxLength(30);
            e.Property(v => v.Device).HasMaxLength(40);
            e.Property(v => v.Country).HasMaxLength(60);
            e.Property(v => v.Region).HasMaxLength(80);
            e.Property(v => v.City).HasMaxLength(80);
            e.HasOne<Card>().WithMany().HasForeignKey(v => v.CardId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LoginEvent>(e =>
        {
            e.HasIndex(l => l.At);
            e.Property(l => l.Method).HasMaxLength(20).IsRequired();
        });

        builder.Entity<SiteVisit>(e =>
        {
            e.HasIndex(v => v.VisitedAt);
            e.HasIndex(v => v.Ip);
            e.Property(v => v.Path).HasMaxLength(120);
            e.Property(v => v.Ip).HasMaxLength(45);
            e.Property(v => v.Source).HasMaxLength(30);
            e.Property(v => v.Device).HasMaxLength(40);
            e.Property(v => v.Country).HasMaxLength(60);
            e.Property(v => v.Region).HasMaxLength(80);
            e.Property(v => v.City).HasMaxLength(80);
        });

        builder.Entity<Invitation>(e =>
        {
            e.Property(i => i.Title).HasMaxLength(100).IsRequired();
            e.Property(i => i.Slug).HasMaxLength(40).IsRequired();
            e.HasIndex(i => i.Slug).IsUnique();
            e.HasIndex(i => i.UserId);
            e.HasQueryFilter(i => !i.IsDeleted);
            e.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(i => i.Plan).HasConversion<string>().HasMaxLength(20).HasDefaultValue(CardPlan.Sencilla);
            e.HasOne(i => i.Template).WithMany().HasForeignKey(i => i.TemplateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(i => i.Guests).WithOne().HasForeignKey(g => g.InvitationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Guest>(e =>
        {
            e.Property(g => g.Name).HasMaxLength(120).IsRequired();
            e.Property(g => g.Phone).HasMaxLength(20).IsRequired();
            e.Property(g => g.Token).HasMaxLength(32).IsRequired();
            e.HasIndex(g => g.Token).IsUnique();
            e.HasIndex(g => new { g.InvitationId, g.Status });
            e.Property(g => g.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(g => g.Message).HasMaxLength(300);
        });

        // Sin FK a la invitación: el borrado en cascada llega por el invitado (invitación → invitados → regalos).
        builder.Entity<Wrapped>(e =>
        {
            e.Property(x => x.Token).HasMaxLength(24).IsRequired();
            e.HasIndex(x => x.Token).IsUnique();
            e.Property(x => x.Who).HasMaxLength(10).IsRequired();
            e.Property(x => x.Title).HasMaxLength(80).IsRequired();
            e.Property(x => x.Partner).HasMaxLength(60).IsRequired();
            e.Property(x => x.SongUrl).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.InvitationId);
            e.HasOne<Invitation>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AlbumPhoto>(e =>
        {
            e.Property(x => x.Url).HasMaxLength(300).IsRequired();
            e.Property(x => x.GuestName).HasMaxLength(AlbumPhoto.MaxNameLength).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.InvitationId, x.CreatedAt });
            e.HasOne<Invitation>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InvitationExtra>(e =>
        {
            e.Property(x => x.Key).HasMaxLength(20).IsRequired();
            e.Property(x => x.Source).HasMaxLength(20).IsRequired();
            e.HasIndex(x => new { x.InvitationId, x.Key }).IsUnique();
            e.HasOne<Invitation>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Testimonial>(e =>
        {
            e.Property(t => t.Quote).HasMaxLength(Testimonial.QuoteMax).IsRequired();
            e.Property(t => t.Name).HasMaxLength(Testimonial.NameMax).IsRequired();
            e.Property(t => t.Business).HasMaxLength(Testimonial.BusinessMax).IsRequired();
            e.Property(t => t.City).HasMaxLength(Testimonial.CityMax).IsRequired();
            e.Property(t => t.PhotoUrl).HasMaxLength(300).IsRequired();
            e.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(t => t.UserId).IsUnique();
            e.HasIndex(t => new { t.Status, t.SortOrder });
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GiftClaim>(e =>
        {
            e.Property(c => c.ItemId).HasMaxLength(24).IsRequired();
            e.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Note).HasMaxLength(200);
            e.HasIndex(c => new { c.InvitationId, c.ItemId });
            e.HasOne<Guest>().WithMany().HasForeignKey(c => c.GuestId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CardClick>(e =>
        {
            e.Property(c => c.Kind).HasMaxLength(20).IsRequired();
            e.HasIndex(c => new { c.CardId, c.ClickedAt });
            e.HasOne<Card>().WithMany().HasForeignKey(c => c.CardId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RefreshToken>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.TokenHash).HasMaxLength(100).IsRequired();
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.UserId);
            e.Ignore(t => t.IsActive);
        });
    }
}
