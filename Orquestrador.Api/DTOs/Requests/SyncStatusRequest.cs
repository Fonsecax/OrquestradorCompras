using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.DTOs.Requests;

public sealed class SyncStatusRequest
{
    public bool Sucesso { get; set; }

    [MaxLength(500)]
    public string? Mensagem { get; set; }

    [Range(0, int.MaxValue)]
    public int MensagensEncontradas { get; set; }

    [Range(0, int.MaxValue)]
    public int Importados { get; set; }

    [Range(0, int.MaxValue)]
    public int Erros { get; set; }

    public DateTime? ExecutadoEm { get; set; }
}
