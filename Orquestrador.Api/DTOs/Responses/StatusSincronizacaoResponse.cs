namespace Orquestrador.Api.DTOs.Responses;

public class StatusSincronizacaoResponse
{
    public string UltimoStatus { get; init; } = "Nunca";
    public DateTime? UltimaExecucaoEm { get; init; }
    public DateTime? UltimaSincronizacaoBemSucedidaEm { get; init; }
    public string? UltimaMensagem { get; init; }
    public int UltimasMensagensEncontradas { get; init; }
    public int UltimosImportados { get; init; }
    public int UltimosErros { get; init; }
    public DateTime? AtualizadoEm { get; init; }
}
