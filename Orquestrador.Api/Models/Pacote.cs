using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Orquestrador.Api.Models
{
    public class Pacote
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        // Relacionamento com o Dono
        [Required]
        public Guid UsuarioId { get; set; }
        [ForeignKey("UsuarioId")]
        public Usuario? Usuario { get; set; }

        public Guid? CompraId { get; set; }
        public Compra? Compra { get; set; }

        [Required]
        [MaxLength(50)]
        public string CodigoRastreio { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Descricao { get; set; } = string.Empty;

        [MaxLength(50)]
        public string StatusAtual { get; set; } = "Aguardando Postagem";

        // Banco em JSONB
        [Column(TypeName = "jsonb")]
        public string HistoricoBruto { get; set; } = "[]"; 

        public DateTime DataCriacao { get; set; } = DateTime.UtcNow;
        public DateTime DataAtualizacao { get; set; } = DateTime.UtcNow;
    }
}
