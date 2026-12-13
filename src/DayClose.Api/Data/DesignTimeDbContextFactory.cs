using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DayClose.Api.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=localhost;Database=dayclose;Username=postgres;Password=postgres";
        if (conn.StartsWith("postgres", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(conn);
            var userInfo = uri.UserInfo.Split(':');
            var user = Uri.UnescapeDataString(userInfo[0]);
            var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
            var db = uri.AbsolutePath.TrimStart('/').Split('?')[0];
            var pgPort = uri.Port > 0 ? uri.Port : 5432;
            conn = $"Host={uri.Host};Port={pgPort};Database={db};Username={user};Password={pass};Ssl Mode=Require;Trust Server Certificate=true";
        }

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(conn).Options;
        return new AppDbContext(options);
    }
}