using System.Text;
using DayClose.Api.Data;
using DayClose.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var conn =
    builder.Configuration["DATABASE_URL"]
    ?? builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL");

if (string.IsNullOrWhiteSpace(conn))
    conn = "Host=localhost;Database=dayclose;Username=postgres;Password=postgres";

if (conn.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
    conn.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
{
    var uri = new Uri(conn);
    var userInfo = uri.UserInfo.Split(':');
    var user = Uri.UnescapeDataString(userInfo[0]);
    var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var db = uri.AbsolutePath.TrimStart('/').Split('?')[0];
    var pgPort = uri.Port > 0 ? uri.Port : 5432;
    conn = $"Host={uri.Host};Port={pgPort};Database={db};Username={user};Password={pass};Ssl Mode=Require;Trust Server Certificate=true";
}

builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(conn));
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("ado", c => c.Timeout = TimeSpan.FromSeconds(90));
builder.Services.AddScoped<AdoClient>();
builder.Services.AddScoped<MicrosoftGraphAuthService>();
builder.Services.AddScoped<SharePointExcelService>();
builder.Services.AddScoped<SharePointWorkbookService>();
builder.Services.AddScoped<MonthSummaryService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddHostedService<AdoPollHostedService>();

var secret = builder.Configuration["DAYCLOSE_SESSION_SECRET"] ?? "dev-only-change-in-production";
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret.PadRight(32).Substring(0, 32)));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            IssuerSigningKey = key,
        };
    });
builder.Services.AddAuthorization();

var corsOrigins = builder.Configuration["DAYCLOSE_CORS_ORIGINS"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? [];
if (corsOrigins.Length == 0)
    corsOrigins = ["http://localhost:3000"];
var corsSet = new HashSet<string>(corsOrigins, StringComparer.OrdinalIgnoreCase);
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.SetIsOriginAllowed(origin =>
    {
        if (string.IsNullOrWhiteSpace(origin))
            return false;
        if (corsSet.Contains(origin))
            return true;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return false;
        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return true;
        return uri.Host.EndsWith(".vercel.app", StringComparison.OrdinalIgnoreCase);
    })
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    await db.Database.MigrateAsync();
    await SharePointWorkbookSeed.EnsureDefaultAsync(db, config);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();