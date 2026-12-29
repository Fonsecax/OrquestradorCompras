using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Models;

namespace Orquestrador.Api.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Pacote> Pacotes { get; set; }
        public DbSet<Compra> Compras { get; set; }
        public DbSet<ItemCompra> ItensCompra { get; set; }
        public DbSet<MensagemEmail> MensagensEmail { get; set; }
        public DbSet<StatusSincronizacao> StatusSincronizacao { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.Email)
                .IsUnique();
            modelBuilder.Entity<Compra>()
                .HasIndex(c => new { c.UsuarioId, c.IdentificadorExterno })
                .IsUnique();
            modelBuilder.Entity<Compra>()
                .HasMany(c => c.Itens).WithOne(i => i.Compra)
                .HasForeignKey(i => i.CompraId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Compra>()
                .HasMany(c => c.Pacotes).WithOne(p => p.Compra)
                .HasForeignKey(p => p.CompraId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<MensagemEmail>()
                .HasIndex(m => new { m.UsuarioId, m.ExternalId }).IsUnique();
            modelBuilder.Entity<Pacote>()
                .HasIndex(p => new { p.UsuarioId, p.CodigoRastreio });
            modelBuilder.Entity<StatusSincronizacao>()
                .HasIndex(s => s.UsuarioId)
                .IsUnique();
            modelBuilder.Entity<StatusSincronizacao>()
                .HasOne(s => s.Usuario)
                .WithMany()
                .HasForeignKey(s => s.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
