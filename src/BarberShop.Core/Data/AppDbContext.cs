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
        public DbSet<AgendamentoHistorico> AgendamentoHistoricos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            // SQL Server rejects the direct OUTPUT clause on tables with enabled triggers.
            modelBuilder.Entity<Agendamento>().ToTable(table =>
            {
                table.HasTrigger("trg_ValidaAgendamento");
                table.HasTrigger("trg_HistoricoStatusAgendamento");
                table.UseSqlOutputClause(false);
            });
            // Garante e-mail único mesmo entre cadastros simultâneos.
            modelBuilder.Entity<Usuario>().HasIndex(u => u.Email).IsUnique();
            // Preserva os códigos usados e limita a um pendente por conta.
            modelBuilder.Entity<PasswordResetCode>()
                .HasIndex(c => c.UsuarioId).IsUnique().HasFilter("[UtilizadoEmUtc] IS NULL");
        }
    }
}
