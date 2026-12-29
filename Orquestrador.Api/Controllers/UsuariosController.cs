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

        [HttpGet("me/export")]
        public async Task<IActionResult> ExportarMeusDados(CancellationToken cancellationToken)
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(claim, out var userId)) return Unauthorized();

            var user = await _context.Usuarios.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Id, u.Nome, u.Email, u.DataCriacao, u.Ativo })
                .SingleOrDefaultAsync(cancellationToken);
            if (user is null) return NotFound();

            var purchases = await _context.Compras.AsNoTracking()
                .Where(c => c.UsuarioId == userId)
                .Select(c => new
                {
                    c.Id, c.Loja, c.IdentificadorExterno, c.Status, c.Total, c.Moeda,
                    c.DataCompra, c.DataCriacao,
                    Itens = c.Itens.Select(i => new { i.Id, i.Nome, i.Quantidade, i.PrecoUnitario, i.ImagemUrl }),
                    Pacotes = c.Pacotes.Select(p => new { p.Id, p.CodigoRastreio, p.Descricao, p.StatusAtual, p.DataCriacao, p.DataAtualizacao })
                }).ToListAsync(cancellationToken);
            var packages = await _context.Pacotes.AsNoTracking()
                .Where(p => p.UsuarioId == userId && p.CompraId == null)
                .Select(p => new { p.Id, p.CodigoRastreio, p.Descricao, p.StatusAtual, p.DataCriacao, p.DataAtualizacao })
                .ToListAsync(cancellationToken);
            var messages = await _context.MensagensEmail.AsNoTracking()
                .Where(m => m.UsuarioId == userId)
                .Select(m => new { m.Id, m.ExternalId, m.Remetente, m.Assunto, m.RecebidaEm, m.Tipo, m.ProcessadaEm })
                .ToListAsync(cancellationToken);
            var syncStatus = await _context.StatusSincronizacao.AsNoTracking()
                .Where(s => s.UsuarioId == userId)
                .Select(s => new { s.UltimoStatus, s.UltimaExecucaoEm, s.UltimaSincronizacaoBemSucedidaEm, s.UltimaMensagem, s.UltimasMensagensEncontradas, s.UltimosImportados, s.UltimosErros })
                .SingleOrDefaultAsync(cancellationToken);

            return Ok(new { ExportedAt = DateTime.UtcNow, User = user, Purchases = purchases, UnlinkedPackages = packages, EmailMessages = messages, EmailSyncStatus = syncStatus });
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
            _context.StatusSincronizacao.RemoveRange(_context.StatusSincronizacao.Where(s => s.UsuarioId == userId));
            _context.Pacotes.RemoveRange(_context.Pacotes.Where(p => p.UsuarioId == userId));
            _context.Compras.RemoveRange(_context.Compras.Where(c => c.UsuarioId == userId));
            _context.Usuarios.Remove(user);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
    }
}
