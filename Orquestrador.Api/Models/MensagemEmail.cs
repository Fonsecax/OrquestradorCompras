using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.Models;

public class MensagemEmail
{
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    [Required, MaxLength(200)] public string ExternalId { get; set; } = string.Empty;
    [MaxLength(320)] public string? Remetente { get; set; }
    [MaxLength(300)] public string? Assunto { get; set; }
    public DateTime? RecebidaEm { get; set; }
    [MaxLength(80)] public string Tipo { get; set; } = "Desconhecida";
    public DateTime ProcessadaEm { get; set; } = DateTime.UtcNow;
}
