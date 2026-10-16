using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.DTOs.Responses;
using Orquestrador.Api.Models;

namespace Orquestrador.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public sealed class ComprasController : ControllerBase
{
    private readonly AppDbContext _context;
    public ComprasController(AppDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CompraResponse>>> Listar(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        return Ok(await _context.Compras.AsNoTracking().Where(c => c.UsuarioId == userId)
            .OrderByDescending(c => c.DataCompra ?? c.DataCriacao)
            .Select(c => new CompraResponse { Id = c.Id, Loja = c.Loja, IdentificadorExterno = c.IdentificadorExterno, Status = c.Status, Total = c.Total, Moeda = c.Moeda, DataCompra = c.DataCompra, DataCriacao = c.DataCriacao })
            .ToListAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<CompraResponse>> Criar([FromBody] CompraRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var compra = new Compra { UsuarioId = userId, Loja = request.Loja.Trim(), IdentificadorExterno = request.IdentificadorExterno?.Trim(), Status = request.Status.Trim(), Total = request.Total, Moeda = request.Moeda.Trim().ToUpperInvariant(), DataCompra = request.DataCompra };
        _context.Compras.Add(compra);
        await _context.SaveChangesAsync(cancellationToken);
        return Created($"api/compras/{compra.Id}", new CompraResponse { Id = compra.Id, Loja = compra.Loja, IdentificadorExterno = compra.IdentificadorExterno, Status = compra.Status, Total = compra.Total, Moeda = compra.Moeda, DataCompra = compra.DataCompra, DataCriacao = compra.DataCriacao });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CompraDetalheResponse>> Obter(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        var compra = await _context.Compras.AsNoTracking()
            .Where(c => c.Id == id && c.UsuarioId == userId)
            .Select(c => new CompraDetalheResponse
            {
                Id = c.Id,
                Loja = c.Loja,
                IdentificadorExterno = c.IdentificadorExterno,
                Status = c.Status,
                Total = c.Total,
                Moeda = c.Moeda,
                DataCompra = c.DataCompra,
                DataCriacao = c.DataCriacao,
                Itens = c.Itens.Select(i => new ItemCompraResponse
                {
                    Id = i.Id, Nome = i.Nome, Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario, ImagemUrl = i.ImagemUrl
                }).ToList(),
                Pacotes = c.Pacotes.Select(p => new PacoteCompraResponse
                {
                    Id = p.Id, CodigoRastreio = p.CodigoRastreio,
                    Descricao = p.Descricao, StatusAtual = p.StatusAtual,
                    DataAtualizacao = p.DataAtualizacao
                }).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        return compra is null ? NotFound() : Ok(compra);
    }
}
