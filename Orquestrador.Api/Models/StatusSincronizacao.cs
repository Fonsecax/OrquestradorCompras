using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.Models;

public class StatusSincronizacao
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public DateTime? UltimaExecucaoEm { get; set; }
    public DateTime? UltimaSincronizacaoBemSucedidaEm { get; set; }

    [MaxLength(30)]
    public string UltimoStatus { get; set; } = "Nunca";

    [MaxLength(500)]
    public string? UltimaMensagem { get; set; }

    public int UltimasMensagensEncontradas { get; set; }
    public int UltimosImportados { get; set; }
    public int UltimosErros { get; set; }

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}
