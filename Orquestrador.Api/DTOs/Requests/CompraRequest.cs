using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.DTOs.Requests;

public sealed class CompraRequest
{
    [Required, MaxLength(120)] public string Loja { get; set; } = string.Empty;
    [MaxLength(150)] public string? IdentificadorExterno { get; set; }
    [MaxLength(50)] public string Status { get; set; } = "Importada";
    [Range(0, 999999999)] public decimal? Total { get; set; }
    [MaxLength(3)] public string Moeda { get; set; } = "BRL";
    public DateTime? DataCompra { get; set; }
}
