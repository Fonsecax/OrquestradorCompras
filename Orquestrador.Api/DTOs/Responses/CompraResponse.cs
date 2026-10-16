namespace Orquestrador.Api.DTOs.Responses;

public class CompraResponse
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

public sealed class CompraDetalheResponse : CompraResponse
{
    public IReadOnlyCollection<ItemCompraResponse> Itens { get; init; } = Array.Empty<ItemCompraResponse>();
    public IReadOnlyCollection<PacoteCompraResponse> Pacotes { get; init; } = Array.Empty<PacoteCompraResponse>();
}

public sealed class ItemCompraResponse
{
    public Guid Id { get; init; }
    public string Nome { get; init; } = string.Empty;
    public int Quantidade { get; init; }
    public decimal? PrecoUnitario { get; init; }
    public string? ImagemUrl { get; init; }
}

public sealed class PacoteCompraResponse
{
    public Guid Id { get; init; }
    public string CodigoRastreio { get; init; } = string.Empty;
    public string Descricao { get; init; } = string.Empty;
    public string StatusAtual { get; init; } = string.Empty;
    public DateTime DataAtualizacao { get; init; }
}
