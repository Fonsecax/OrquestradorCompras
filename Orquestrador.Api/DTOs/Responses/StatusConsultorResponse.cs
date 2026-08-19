using System;
using System.Collections.Generic;

namespace Orquestrador.Api.DTOs.Responses
{
    public class StatusConsultorResponse
    {
        public int TotalPacotes { get; set; }
        public int Entregues { get; set; }
        public int EmTransito { get; set; }
        public int ProximosDaEntrega { get; set; }
        public int AguardandoMovimentacao { get; set; }
        public DateTime AtualizadoEm { get; set; }
        public IEnumerable<PacoteResponse> Pacotes { get; set; } = Array.Empty<PacoteResponse>();
    }
}
