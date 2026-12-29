using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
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
        if (await _context.Usuarios.AnyAsync(u => u.Email == email))
            return Problem(title: "Este e-mail já está cadastrado.", statusCode: StatusCodes.Status409Conflict);

        var user = new Usuario { Nome = request.Nome.Trim(), Email = email };
        user.PasswordHash = _passwords.Hash(request.Password);
        _context.Usuarios.Add(user);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Duas requisições simultâneas com o mesmo e-mail: o índice único protege a conta.
            return Problem(title: "Este e-mail já está cadastrado.", statusCode: StatusCodes.Status409Conflict);
        }
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Nome, user.Email });
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email && u.Ativo);
        if (user?.PasswordHash is null || !_passwords.Verify(request.Password, user.PasswordHash))
            return Problem(title: "E-mail ou senha inválidos.", statusCode: StatusCodes.Status401Unauthorized);

        var expiresAt = DateTime.UtcNow.AddHours(_configuration.GetValue("Jwt:ExpiresHours", 2));
        return Ok(new
        {
            Token = CreateToken(user, expiresAt),
            ExpiresAt = expiresAt,
            User = new { user.Id, user.Nome, user.Email }
        });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var user = await _context.Usuarios.AsNoTracking()
            .Where(u => u.Id == userId && u.Ativo)
            .Select(u => new { u.Id, u.Nome, u.Email, u.DataCriacao })
            .SingleOrDefaultAsync(cancellationToken);
        return user is null ? Unauthorized() : Ok(user);
    }

    private string CreateToken(Usuario user, DateTime expiresAt)
    {
        var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!);
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, user.Nome)
            }),
            Expires = expiresAt,
            Issuer = _configuration["Jwt:Issuer"],
            Audience = _configuration["Jwt:Audience"],
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256)
        };
        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }
}
