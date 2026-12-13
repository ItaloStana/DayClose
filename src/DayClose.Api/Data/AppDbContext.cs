using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<SharePointWorkbook> SharePointWorkbooks => Set<SharePointWorkbook>();
    public DbSet<WorkDay> WorkDays => Set<WorkDay>();
    public DbSet<ClosedWorkItem> ClosedWorkItems => Set<ClosedWorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppSettings>().HasData(new AppSettings { Id = 1 });
        modelBuilder.Entity<WorkDay>()
            .HasIndex(w => new { w.SharePointWorkbookId, w.WorkDate })
            .IsUnique();
        modelBuilder.Entity<WorkDay>()
            .HasOne(w => w.SharePointWorkbook)
            .WithMany()
            .HasForeignKey(w => w.SharePointWorkbookId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ClosedWorkItem>()
            .HasIndex(c => new { c.WorkDayId, c.WiId })
            .IsUnique();
    }
}