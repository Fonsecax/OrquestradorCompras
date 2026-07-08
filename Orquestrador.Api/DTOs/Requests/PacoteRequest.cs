using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Orquestrador.Api.DTOs.Requests
{
    public class PacoteRequest
    {
        [Required(ErrorMessage = "O cÃ³digo de rastreio Ã© obrigatÃ³rio.")]
        [MinLength(5, ErrorMessage = "CÃ³digo de rastreio invÃ¡lido.")]
        public string CodigoRastreio { get; set; } = string.Empty;

        [Required(ErrorMessage = "A descriÃ§Ã£o Ã© obrigatÃ³ria.")]
        public string Descricao { get; set; } = string.Empty;
    }
}