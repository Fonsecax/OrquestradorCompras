using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.Models;

public class ItemCompra
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public Guid CompraId { get; set; }
    public Compra? Compra { get; set; }
    [Required, MaxLength(200)] public string Nome { get; set; } = string.Empty;
    [Range(1, int.MaxValue)] public int Quantidade { get; set; } = 1;
    public decimal? PrecoUnitario { get; set; }
    [MaxLength(500)] public string? ImagemUrl { get; set; }
}
