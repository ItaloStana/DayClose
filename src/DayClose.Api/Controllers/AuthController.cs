using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace DayClose.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IConfiguration config) : ControllerBase
{
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest req)
    {
        var user = config["DAYCLOSE_AUTH_USER"] ?? "italo";
        var pass = config["DAYCLOSE_AUTH_PASSWORD"];
        if (string.IsNullOrEmpty(pass))
            return Unauthorized(new { error = "Auth não configurado no servidor" });
        if (!string.Equals(req.Username, user, StringComparison.Ordinal) || req.Password != pass)
            return Unauthorized(new { error = "Credenciais inválidas" });

        var secret = config["DAYCLOSE_SESSION_SECRET"] ?? "dev-only-change-in-production";
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret.PadRight(32).Substring(0, 32)));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.Name, user)],
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);
        return Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
    }

    public record LoginRequest(string Username, string Password);
}