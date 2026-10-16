using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace Orquestrador.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UsuariosController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsuariosController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Usuario>>> GetUsuarios()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(claim, out var id)) return Unauthorized();
            return Ok(await _context.Usuarios.AsNoTracking().Where(u => u.Id == id)
                .Select(u => new { u.Id, u.Nome, u.Email, u.DataCriacao, u.Ativo }).ToListAsync());
        }

        [HttpDelete("me")]
        public async Task<IActionResult> DeleteMinhaConta(CancellationToken cancellationToken)
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(claim, out var userId)) return Unauthorized();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            var user = await _context.Usuarios.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
            if (user is null) return NotFound();

            _context.MensagensEmail.RemoveRange(_context.MensagensEmail.Where(m => m.UsuarioId == userId));
            _context.Pacotes.RemoveRange(_context.Pacotes.Where(p => p.UsuarioId == userId));
            _context.Compras.RemoveRange(_context.Compras.Where(c => c.UsuarioId == userId));
            _context.Usuarios.Remove(user);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
    }
}
