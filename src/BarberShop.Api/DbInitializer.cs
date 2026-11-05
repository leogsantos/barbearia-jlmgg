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
            await using var transaction = await context.Database.BeginTransactionAsync();

            // 1. Garante que as categorias necessárias existam
            var nomesCategorias = new[]
            {
                "Cabelo",
                "Barba",
                "Combos",
                "Serviços",
                "Químicas"
            };

            foreach (var nomeCategoria in nomesCategorias)
            {
                if (!await context.CategoriaServicos.AnyAsync(c => c.Nome == nomeCategoria))
                {
                    context.CategoriaServicos.Add(new CategoriaServico { Nome = nomeCategoria });
                }
            }
            await context.SaveChangesAsync();

            var categorias = await context.CategoriaServicos
                .Where(c => nomesCategorias.Contains(c.Nome))
                .ToDictionaryAsync(c => c.Nome, c => c);

            // 2. Remove os serviços antigos que não fazem parte do catálogo atual
            var servicosObsoletos = await context.Servicos
                .Where(s => s.Nome == "Corte Clássico" || s.Nome == "Barba Terapia")
                .ToListAsync();

            foreach (var servico in servicosObsoletos)
            {
                servico.Ativo = false;
            }

            // 3. Insere ou reativa os serviços oficiais do catálogo
            var servicosSeed = new (string Nome, decimal? Preco, string Categoria, int Duracao)[]
            {
                ("Corte Rápido", null, "Cabelo", 30),
                ("Corte com Lavagem", null, "Cabelo", 45),
                ("Corte + Barba", 70.00m, "Combos", 60),
                ("Corte + Sobrancelha", 55.00m, "Combos", 45),
                ("Barba", 20.00m, "Barba", 30),
                ("Sobrancelha", 15.00m, "Barba", 20),
                ("Pezinho", 15.00m, "Barba", 15),
                ("Luzes", 60.00m, "Químicas", 90),
                ("Botox Capilar", 100.00m, "Químicas", 60),
                ("Platinado", 120.00m, "Químicas", 120)
            };

            foreach (var dadosServico in servicosSeed)
            {
                var servico = await context.Servicos
                    .FirstOrDefaultAsync(s => s.Nome == dadosServico.Nome);

                if (servico == null)
                {
                    context.Servicos.Add(new Servico
                    {
                        Nome = dadosServico.Nome,
                        Preco = dadosServico.Preco,
                        CategoriaServicoId = categorias[dadosServico.Categoria].CategoriaServicoId,
                        DuracaoMinutos = dadosServico.Duracao,
                        Ativo = true
                    });
                }
                else
                {
                    servico.Preco = dadosServico.Preco;
                    servico.CategoriaServicoId = categorias[dadosServico.Categoria].CategoriaServicoId;
                    servico.DuracaoMinutos = dadosServico.Duracao;
                    servico.Ativo = true;
                }
            }

            // 4. Inserir pelo menos 3 Barbeiros
            var barbeirosSeed = new[]
            {
                new { Nome = "Carlos Silva", Iniciais = "CS" },
                new { Nome = "Lucas Mendes", Iniciais = "LM" },
                new { Nome = "Mateus Souza", Iniciais = "MS" }
            };

            foreach (var barbeiroSeed in barbeirosSeed)
            {
                if (!await context.Barbeiros.AnyAsync(b => b.Nome == barbeiroSeed.Nome))
                {
                    context.Barbeiros.Add(new Barbeiro
                    {
                        Nome = barbeiroSeed.Nome,
                        Iniciais = barbeiroSeed.Iniciais
                    });
                }
            }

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
            await transaction.CommitAsync();
        }
    }
}