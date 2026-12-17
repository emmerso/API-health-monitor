using Microsoft.EntityFrameworkCore;
using UpCheck.Models;

namespace UpCheck.Data;

public class UpCheckDb(DbContextOptions<UpCheckDb> options) : DbContext(options)
{
    public DbSet<MonitoredSite> Sites => Set<MonitoredSite>();
    public DbSet<CheckRecord> Checks => Set<CheckRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MonitoredSite>()
            .HasIndex(s => s.Url)
            .IsUnique();

        modelBuilder.Entity<MonitoredSite>()
            .HasMany(s => s.Checks)
            .WithOne()
            .HasForeignKey(c => c.MonitoredSiteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
