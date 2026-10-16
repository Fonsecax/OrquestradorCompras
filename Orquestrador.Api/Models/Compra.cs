using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.Models;

public class Compra
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    [Required, MaxLength(120)] public string Loja { get; set; } = string.Empty;
    [MaxLength(150)] public string? IdentificadorExterno { get; set; }
    [MaxLength(50)] public string Status { get; set; } = "Importada";
    public decimal? Total { get; set; }
    [MaxLength(3)] public string Moeda { get; set; } = "BRL";
    public DateTime? DataCompra { get; set; }
    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;
    public ICollection<ItemCompra> Itens { get; set; } = new List<ItemCompra>();
    public ICollection<Pacote> Pacotes { get; set; } = new List<Pacote>();
}
