using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Responses;
using Orquestrador.Api.Services.Interfaces;

namespace Orquestrador.Api.Services
{
    public class ConsultorStatusService : IConsultorStatusService
    {
        private readonly AppDbContext _context;

        public ConsultorStatusService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<StatusConsultorResponse?> ObterResumoAsync(ClaimsPrincipal usuario)
        {
            var claim = usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(claim, out var usuarioId))
                return null;

            var pacotes = await _context.Pacotes
                .AsNoTracking()
                .Where(p => p.UsuarioId == usuarioId)
                .OrderByDescending(p => p.DataAtualizacao)
                .ThenByDescending(p => p.DataCriacao)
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

            return new StatusConsultorResponse
            {
                TotalPacotes = pacotes.Count,
                Entregues = pacotes.Count(p => p.StatusAtual == "Entregue"),
                EmTransito = pacotes.Count(p => p.StatusAtual is "Objeto Postado" or "Em TrÃ¢nsito"),
                ProximosDaEntrega = pacotes.Count(p => p.StatusAtual == "Saiu para Entrega"),
                AguardandoMovimentacao = pacotes.Count(p => p.StatusAtual == "Aguardando Postagem"),
                AtualizadoEm = DateTime.UtcNow,
                Pacotes = pacotes
            };
        }
    }
}
