namespace Orquestrador.Api.DTOs.Responses;

public sealed class CompraResponse
{
    public Guid Id { get; init; }
    public string Loja { get; init; } = string.Empty;
    public string? IdentificadorExterno { get; init; }
    public string Status { get; init; } = string.Empty;
    public decimal? Total { get; init; }
    public string Moeda { get; init; } = string.Empty;
    public DateTime? DataCompra { get; init; }
    public DateTime DataCriacao { get; init; }
}
