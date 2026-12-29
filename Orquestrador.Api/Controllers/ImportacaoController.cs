using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.DTOs.Responses;
using Orquestrador.Api.Models;

namespace Orquestrador.Api.Controllers;

[ApiController]
[Route("api/importacao")]
public sealed class ImportacaoController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    public ImportacaoController(AppDbContext context, IConfiguration configuration) { _context = context; _configuration = configuration; }

    [HttpPost("email")]
    public async Task<IActionResult> ImportarEmail([FromBody] EmailImportRequest request, CancellationToken cancellationToken)
    {
        var userId = ResolveUserId();
        if (userId is null) return Unauthorized();
        var externalId = request.ExternalId.Trim();
        var trackingCode = request.CodigoRastreio.Trim();
        var store = request.Loja.Trim();
        if (string.IsNullOrWhiteSpace(externalId) || string.IsNullOrWhiteSpace(trackingCode) || string.IsNullOrWhiteSpace(store))
            return BadRequest("ExternalId, CodigoRastreio e Loja são obrigatórios.");
        if (await _context.MensagensEmail.AnyAsync(m => m.UsuarioId == userId.Value && m.ExternalId == externalId, cancellationToken))
            return Ok(new { Imported = false, Reason = "Mensagem já processada." });

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var message = new MensagemEmail { UsuarioId = userId.Value, ExternalId = externalId, Remetente = request.Remetente, Assunto = request.Assunto, RecebidaEm = request.RecebidaEm, Tipo = request.Tipo.Trim() };
            var purchase = await _context.Compras
                .FirstOrDefaultAsync(c => c.UsuarioId == userId.Value &&
                    (c.IdentificadorExterno == externalId || c.Pacotes.Any(p => p.CodigoRastreio == trackingCode)), cancellationToken);
            if (purchase is null)
            {
                purchase = new Compra { UsuarioId = userId.Value, Loja = request.Loja.Trim(), IdentificadorExterno = externalId, Status = "Em transporte", DataCompra = request.RecebidaEm };
                _context.Compras.Add(purchase);
            }
            if (!await _context.Pacotes.AnyAsync(p => p.UsuarioId == userId.Value && p.CodigoRastreio == trackingCode, cancellationToken))
                _context.Pacotes.Add(new Pacote { UsuarioId = userId.Value, Compra = purchase, CodigoRastreio = trackingCode, Descricao = request.Descricao ?? "Importado de e-mail" });
            _context.MensagensEmail.Add(message);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { Imported = true, MessageId = message.Id, PurchaseId = purchase.Id });
        }
        catch (DbUpdateException)
        {
            if (await _context.MensagensEmail.AsNoTracking().AnyAsync(m => m.UsuarioId == userId.Value && m.ExternalId == externalId, cancellationToken))
                return Ok(new { Imported = false, Reason = "Mensagem já processada." });
            throw;
        }
    }

    [HttpPost("sync-status")]
    public async Task<IActionResult> RegistrarSyncStatus([FromBody] SyncStatusRequest request, CancellationToken cancellationToken)
    {
        var userId = ResolveUserId();
        if (userId is null) return Unauthorized();

        var executedAt = (request.ExecutadoEm ?? DateTime.UtcNow).ToUniversalTime();
        var status = await _context.StatusSincronizacao
            .SingleOrDefaultAsync(s => s.UsuarioId == userId.Value, cancellationToken);
        if (status is null)
        {
            status = new StatusSincronizacao { UsuarioId = userId.Value };
            _context.StatusSincronizacao.Add(status);
        }

        status.UltimaExecucaoEm = executedAt;
        status.UltimoStatus = request.Sucesso ? "Sucesso" : "Erro";
        status.UltimaMensagem = request.Mensagem;
        status.UltimasMensagensEncontradas = request.MensagensEncontradas;
        status.UltimosImportados = request.Importados;
        status.UltimosErros = request.Erros;
        status.AtualizadoEm = DateTime.UtcNow;
        if (request.Sucesso)
            status.UltimaSincronizacaoBemSucedidaEm = executedAt;

        await _context.SaveChangesAsync(cancellationToken);
        return Ok();
    }

    [HttpGet("status")]
    [Authorize]
    public async Task<IActionResult> ObterStatus(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var status = await _context.StatusSincronizacao.AsNoTracking()
            .Where(s => s.UsuarioId == userId)
            .Select(s => new StatusSincronizacaoResponse
            {
                UltimoStatus = s.UltimoStatus,
                UltimaExecucaoEm = s.UltimaExecucaoEm,
                UltimaSincronizacaoBemSucedidaEm = s.UltimaSincronizacaoBemSucedidaEm,
                UltimaMensagem = s.UltimaMensagem,
                UltimasMensagensEncontradas = s.UltimasMensagensEncontradas,
                UltimosImportados = s.UltimosImportados,
                UltimosErros = s.UltimosErros,
                AtualizadoEm = s.AtualizadoEm
            })
            .SingleOrDefaultAsync(cancellationToken);
        return Ok(status ?? new StatusSincronizacaoResponse());
    }

    private Guid? ResolveUserId()
    {
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var jwtUserId)) return jwtUserId;
        var key = HttpContext.Request.Headers["X-Email-Ingestion-Key"].FirstOrDefault();
        var configuredKey = _configuration["EmailIngestion:Key"];
        var configuredUser = _configuration["EmailIngestion:UserId"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(configuredKey) || key.Length != configuredKey.Length || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(configuredKey))) return null;
        return Guid.TryParse(configuredUser, out var integrationUserId) ? integrationUserId : null;
    }
}
