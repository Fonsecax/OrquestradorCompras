using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.DTOs.Responses;
using Orquestrador.Api.Models;
using Orquestrador.Api.Services.Interfaces;

namespace Orquestrador.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PacotesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConsultorStatusService _consultorStatusService;

        public PacotesController(AppDbContext context, IConsultorStatusService consultorStatusService) 
        {
            _context = context;
            _consultorStatusService = consultorStatusService;
        }

        [HttpGet("status-consultor")]
        public async Task<ActionResult<StatusConsultorResponse>> ObterStatusConsultor()
        {
            var resumo = await _consultorStatusService.ObterResumoAsync(User);
            return resumo is null
                ? Unauthorized("Token invÃ¡lido ou expirado.")
                : Ok(resumo);
        }

        [HttpPost]
        public async Task<ActionResult<PacoteResponse>> CriarPacote([FromBody] PacoteRequest request)
        {
            var nameIdentifierClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            
            if (string.IsNullOrEmpty(nameIdentifierClaim))
                return Unauthorized("Token invÃ¡lido ou sem identificaÃ§Ã£o de usuÃ¡rio.");

            if (!Guid.TryParse(nameIdentifierClaim, out var usuarioIdLogado))
                return Unauthorized("Identificação de usuário inválida.");

            var pacote = new Pacote
            {
                CodigoRastreio = request.CodigoRastreio,
                Descricao = request.Descricao,
                UsuarioId = usuarioIdLogado
            };

            _context.Pacotes.Add(pacote);
            await _context.SaveChangesAsync();

            // Model -> Response 
            var response = new PacoteResponse
            {
                Id = pacote.Id,
                CodigoRastreio = pacote.CodigoRastreio,
                Descricao = pacote.Descricao,
                StatusAtual = pacote.StatusAtual,
                DataCriacao = pacote.DataCriacao,
                HistoricoBruto = pacote.HistoricoBruto
            };

            return CreatedAtAction(nameof(CriarPacote), new { id = pacote.Id }, response);
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<PacoteResponse>>> ListarPacotes()
        {
            var nameIdentifierClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            
            if (string.IsNullOrEmpty(nameIdentifierClaim))
                return Unauthorized("Token invÃ¡lido ou expirado.");

            if (!Guid.TryParse(nameIdentifierClaim, out var usuarioIdLogado))
                return Unauthorized("Identificação de usuário inválida.");

            var pacotes = await _context.Pacotes
                .Where(p => p.UsuarioId == usuarioIdLogado)
                .OrderByDescending(p => p.DataCriacao)
                .Select(p => new PacoteResponse
                {
                    Id = p.Id,
                    CodigoRastreio = p.CodigoRastreio,
                    Descricao = p.Descricao,
                    StatusAtual = p.StatusAtual,
                    DataCriacao = p.DataCriacao,
                    HistoricoBruto = p.HistoricoBruto
                })
                .ToListAsync();

            return Ok(pacotes);
        }
    }
}
