using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MotoGarage.Domain;

namespace MotoGarage.Data;

public class AppDb(DbContextOptions<AppDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Guide> Guides => Set<Guide>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Workshop> Workshops => Set<Workshop>();
    public DbSet<MaintenanceEntry> MaintenanceEntries => Set<MaintenanceEntry>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Guide>().Property(c => c.Cost).HasPrecision(10, 2);
        builder.Entity<Guide>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Guide_Minutes", "Minutes BETWEEN 1 AND 1000");
            t.HasCheckConstraint("CK_Guide_Cost", "CAST(Cost AS decimal(10,2)) BETWEEN 0 AND 100000");
            t.HasCheckConstraint("CK_Guide_Level", "Level BETWEEN 1 AND 3");
        });
        builder.Entity<MaintenanceEntry>().HasKey(e => new { e.UserId, e.GuideId });
        builder.Entity<MaintenanceEntry>().HasOne<IdentityUser>().WithMany().HasForeignKey(e => e.UserId);
        builder.Entity<MaintenanceEntry>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Booking_Status", "Status BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_Maintenance_Odometer", "OdometerKm IS NULL OR OdometerKm BETWEEN 0 AND 1000000");
        });
        builder.Entity<Review>().HasKey(r => new { r.UserId, r.GuideId });
        builder.Entity<Review>().HasOne<IdentityUser>().WithMany().HasForeignKey(r => r.UserId);
        builder.Entity<Review>().ToTable(t =>
            t.HasCheckConstraint("CK_Review_Rating", "Rating BETWEEN 1 AND 5"));
        SeedCatalog.Apply(builder);
    }
}
