using FoodRescue.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<EmailOtpRecord> EmailOtpRecords => Set<EmailOtpRecord>();
    public DbSet<FoodListing> FoodListings => Set<FoodListing>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ListingReport> ListingReports => Set<ListingReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<FoodListing>(entity =>
        {
            entity.ToTable("FoodListings", tb =>
            {
                tb.HasTrigger("trg_PreventInvalidListing");
            });

            entity.Property(e => e.OriginalPrice).HasPrecision(10, 2);
            entity.Property(e => e.DiscountedPrice).HasPrecision(10, 2);

            entity.HasIndex(e => new { e.Status, e.PickupDeadline });
            entity.HasIndex(e => e.Category);

            entity.HasOne(e => e.Shopkeeper)
                  .WithMany(u => u.Listings)
                  .HasForeignKey(e => e.ShopkeeperId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Reservation>(entity =>
        {
            entity.ToTable("Reservations", tb =>
            {
                tb.HasTrigger("trg_AfterReservationInsert");
                tb.HasTrigger("trg_AfterReservationStatusUpdate");
            });

            entity.Property(e => e.UnitPriceAtBooking).HasPrecision(10, 2);
            entity.Property(e => e.TotalCashDue).HasPrecision(10, 2);

            entity.HasIndex(e => new { e.Status, e.CreatedAt });
            entity.HasIndex(e => e.PickupOtp4Digit);

            entity.HasOne(e => e.Customer)
                  .WithMany(u => u.Reservations)
                  .HasForeignKey(e => e.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.FoodListing)
                  .WithMany(l => l.Reservations)
                  .HasForeignKey(e => e.FoodListingId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ListingReport>(entity =>
        {
            entity.ToTable("ListingReports");

            entity.HasIndex(e => e.Status);

            entity.HasOne(e => e.FoodListing)
                  .WithMany(l => l.Reports)
                  .HasForeignKey(e => e.FoodListingId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Reporter)
                  .WithMany(u => u.Reports)
                  .HasForeignKey(e => e.ReporterId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<EmailOtpRecord>(entity =>
        {
            entity.ToTable("EmailOtpRecords");
            entity.HasIndex(e => new { e.UserId, e.Purpose, e.IsUsed });

            entity.HasOne(e => e.User)
                  .WithMany()
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
