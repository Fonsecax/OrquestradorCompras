using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Orquestrador.Api.DTOs.Requests
{
    public class PacoteRequest
    {
        [Required(ErrorMessage = "O código de rastreio é obrigatório.")]
        [MinLength(5, ErrorMessage = "Código de rastreio inválido.")]
        public string CodigoRastreio { get; set; } = string.Empty;

        [Required(ErrorMessage = "A descrição é obrigatória.")]
        public string Descricao { get; set; } = string.Empty;
    }
}