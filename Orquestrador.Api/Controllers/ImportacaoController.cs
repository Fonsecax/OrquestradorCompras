using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.Models;

namespace Orquestrador.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/importacao")]
public sealed class ImportacaoController : ControllerBase
{
    private readonly AppDbContext _context;
    public ImportacaoController(AppDbContext context) => _context = context;

    [HttpPost("email")]
    public async Task<IActionResult> ImportarEmail([FromBody] EmailImportRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var externalId = request.ExternalId.Trim();
        if (await _context.MensagensEmail.AnyAsync(m => m.UsuarioId == userId && m.ExternalId == externalId, cancellationToken))
            return Ok(new { Imported = false, Reason = "Mensagem já processada." });

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var message = new MensagemEmail { UsuarioId = userId, ExternalId = externalId, Remetente = request.Remetente, Assunto = request.Assunto, RecebidaEm = request.RecebidaEm, Tipo = request.Tipo.Trim() };
        var purchase = await _context.Compras.FirstOrDefaultAsync(c => c.UsuarioId == userId && c.IdentificadorExterno == externalId, cancellationToken);
        if (purchase is null)
        {
            purchase = new Compra { UsuarioId = userId, Loja = request.Loja.Trim(), IdentificadorExterno = externalId, Status = "Em transporte", DataCompra = request.RecebidaEm };
            _context.Compras.Add(purchase);
        }
        if (!await _context.Pacotes.AnyAsync(p => p.UsuarioId == userId && p.CodigoRastreio == request.CodigoRastreio.Trim(), cancellationToken))
            _context.Pacotes.Add(new Pacote { UsuarioId = userId, Compra = purchase, CodigoRastreio = request.CodigoRastreio.Trim(), Descricao = request.Descricao ?? "Importado de e-mail" });
        _context.MensagensEmail.Add(message);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new { Imported = true, MessageId = message.Id, PurchaseId = purchase.Id });
    }
}
