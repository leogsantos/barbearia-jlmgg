using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BarberShop.Data;
using BarberShop.Models;

namespace BarberShop.Api
{
    public static class DbInitializer
    {
        public static async Task Initialize(AppDbContext context, IPasswordHasher<Usuario> passwordHasher, IConfiguration configuration)
        {
            // Aplica as migrações pendentes automaticamente se houver
            await context.Database.MigrateAsync();

            // 1. Verifica se já existem categorias para evitar duplicação (Idempotência)
            if (await context.CategoriaServicos.AnyAsync())
            {
                return; // O banco já foi populado anteriormente
            }

            // 2. Inserir Categorias de Serviço
            var categorias = new List<CategoriaServico>
            {
                new CategoriaServico { Nome = "Cabelo" },
                new CategoriaServico { Nome = "Barba" },
                new CategoriaServico { Nome = "Combos" }
            };
            context.CategoriaServicos.AddRange(categorias);
            await context.SaveChangesAsync();

            // 3. Inserir Serviços (com preços baseados no PIM)
            var servicos = new List<Servico>
            {
                new Servico { Nome = "Corte Clássico", Preco = 45.00m, CategoriaServicoId = categorias[0].CategoriaServicoId },
                new Servico { Nome = "Barba Terapia", Preco = 35.00m, CategoriaServicoId = categorias[1].CategoriaServicoId },
                new Servico { Nome = "Corte + Barba", Preco = 70.00m, CategoriaServicoId = categorias[2].CategoriaServicoId }
            };
            context.Servicos.AddRange(servicos);

            // 4. Inserir pelo menos 3 Barbeiros
            var barbeiros = new List<Barbeiro>
            {
                new Barbeiro { Nome = "Carlos Silva", Iniciais = "CS" },
                new Barbeiro { Nome = "Lucas Mendes", Iniciais = "LM" },
                new Barbeiro { Nome = "Mateus Souza", Iniciais = "MS" }
            };
            context.Barbeiros.AddRange(barbeiros);

            // 5. Inserir o Usuário Admin (Lendo a senha de forma segura via configuração/.env)
            var adminEmail = configuration["AdminSettings:Email"] ?? "admin@barbeariajlmgg.com";
            var adminPassword = configuration["AdminSettings:Password"]
                ?? throw new InvalidOperationException("AdminSettings:Password nao esta configurada.");

            if (!await context.Usuarios.AnyAsync(u => u.Email == adminEmail))
            {
                var adminUser = new Usuario
                {
                    Nome = "Administrador JLMGG",
                    Email = adminEmail,
                    TipoUsuario = "Admin",
                    Telefone = string.Empty
                };

                // Gera o hash seguro da senha usando o ASP.NET Core Identity nativo
                adminUser.Senha = passwordHasher.HashPassword(adminUser, adminPassword);

                context.Usuarios.Add(adminUser);
            }

            await context.SaveChangesAsync();
        }
    }
}