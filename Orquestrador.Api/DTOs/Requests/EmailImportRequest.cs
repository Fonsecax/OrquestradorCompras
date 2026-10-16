using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.DTOs.Requests;

public sealed class EmailImportRequest
{
    [Required, MaxLength(200)] public string ExternalId { get; set; } = string.Empty;
    [MaxLength(320)] public string? Remetente { get; set; }
    [MaxLength(300)] public string? Assunto { get; set; }
    public DateTime? RecebidaEm { get; set; }
    [Required, MaxLength(50)] public string CodigoRastreio { get; set; } = string.Empty;
    [Required, MaxLength(120)] public string Loja { get; set; } = "Não identificada";
    [MaxLength(100)] public string? Descricao { get; set; }
    [MaxLength(80)] public string Tipo { get; set; } = "Envio";
}
