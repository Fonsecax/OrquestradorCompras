using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Orquestrador.Api.DTOs.Responses
{
    public class PacoteResponse
    {
        public Guid Id { get; set; }
        public string CodigoRastreio { get; set; } = string.Empty;
        public string Descricao { get; set; } = string.Empty;
        public string StatusAtual { get; set; } = string.Empty;
        public DateTime DataCriacao { get; set; }
        public string? HistoricoBruto { get; set; } 
    }
}