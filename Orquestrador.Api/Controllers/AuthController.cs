using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.Models;
using Orquestrador.Api.Services;

namespace Orquestrador.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly PasswordService _passwords;

    public AuthController(AppDbContext context, IConfiguration configuration, PasswordService passwords)
    {
        _context = context;
        _configuration = configuration;
        _passwords = passwords;
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _context.Usuarios.AnyAsync(u => u.Email == email)) return Conflict("Não foi possível criar a conta.");
        var user = new Usuario { Nome = request.Nome.Trim(), Email = email };
        user.PasswordHash = _passwords.Hash(request.Password);
        _context.Usuarios.Add(user);
        await _context.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Nome, user.Email });
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email && u.Ativo);
        if (user?.PasswordHash is null || !_passwords.Verify(request.Password, user.PasswordHash)) return Unauthorized("Credenciais inválidas.");
        var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!);
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Email, user.Email), new Claim(ClaimTypes.Name, user.Nome) }),
            Expires = DateTime.UtcNow.AddHours(2),
            Issuer = _configuration["Jwt:Issuer"],
            Audience = _configuration["Jwt:Audience"],
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256)
        };
        var handler = new JwtSecurityTokenHandler();
        return Ok(new { Token = handler.WriteToken(handler.CreateToken(descriptor)) });
    }
}
