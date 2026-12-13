using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<WorkDay> WorkDays => Set<WorkDay>();
    public DbSet<ClosedWorkItem> ClosedWorkItems => Set<ClosedWorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppSettings>().HasData(new AppSettings { Id = 1 });
        modelBuilder.Entity<WorkDay>()
            .HasIndex(w => w.WorkDate)
            .IsUnique();
        modelBuilder.Entity<ClosedWorkItem>()
            .HasIndex(c => new { c.WorkDayId, c.WiId })
            .IsUnique();
    }
}