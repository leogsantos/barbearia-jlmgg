using Microsoft.EntityFrameworkCore;
using BarberShop.Models;

namespace BarberShop.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Barbeiro> Barbeiros { get; set; }
        public DbSet<CategoriaServico> CategoriaServicos { get; set; }
        public DbSet<Servico> Servicos { get; set; }
        public DbSet<Agendamento> Agendamentos { get; set; }
        public DbSet<PasswordResetCode> PasswordResetCodes { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            // A consulta antes do cadastro melhora a mensagem de erro, mas não evita
            // dois pedidos simultâneos. O índice garante a unicidade também no banco.
            modelBuilder.Entity<Usuario>().HasIndex(u => u.Email).IsUnique();
            // Códigos antigos permanecem para controlar tentativas e frequência.
            // O filtro permite vários registros usados, mas só um código pendente por conta.
            modelBuilder.Entity<PasswordResetCode>()
                .HasIndex(c => c.UsuarioId).IsUnique().HasFilter("[UtilizadoEmUtc] IS NULL");
        }
    }
}
