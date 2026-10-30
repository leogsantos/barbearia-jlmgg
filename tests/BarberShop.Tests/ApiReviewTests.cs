using System.Net;
using System.Net.Http.Json;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BarberShop.Contracts;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

// Os testes anteriores já cobrem o fluxo principal. Estes casos conferem os limites
// administrativos e a mudança de uma conta depois de o JWT ter sido emitido.
public sealed class ApiReviewTests : ApiTestBase
{
    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en-US")]
    public void Service_price_validation_is_independent_of_server_culture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var request = new CriarServicoRequest
            {
                CategoriaServicoId = 1, Nome = "Preço com centavos", Preco = 45.90m, DuracaoMinutos = 30
            };
            var errors = new List<ValidationResult>();
            Assert.True(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
            Assert.Empty(errors);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Admin_can_register_service_and_response_preserves_nullable_price()
    {
        using var admin = await LoginAsync(TestData.AdminEmail);
        using var created = await admin.PostAsJsonAsync("/api/admin/servicos", new
        {
            categoriaServicoId = 1, nome = "Serviço criado pela API", preco = (decimal?)null, duracaoMinutos = 60
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await JsonAsync(created);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("preco").ValueKind);
        var id = body.GetProperty("servicoId").GetInt32();
        var saved = await Factory.WithDatabaseAsync(db => db.Servicos.AsNoTracking().SingleAsync(s => s.ServicoId == id));
        Assert.True(saved.Ativo);
        Assert.Equal(60, saved.DuracaoMinutos);
        Assert.Null(saved.Preco);
    }

    [Theory]
    [InlineData(2, 30, 45)] // Categoria existente, mas inativa.
    [InlineData(999, 30, 45)]
    [InlineData(1, 0, 45)]
    [InlineData(1, 30, -1)]
    public async Task Admin_cannot_register_invalid_service(int category, int duration, int price)
    {
        using var admin = await LoginAsync(TestData.AdminEmail);
        using var result = await admin.PostAsJsonAsync("/api/admin/servicos", new
        {
            categoriaServicoId = category, nome = "Serviço inválido", preco = price, duracaoMinutos = duration
        }, TestContext.Current.CancellationToken);
        await AssertErrorAsync(result, HttpStatusCode.BadRequest);
        Assert.False(await Factory.WithDatabaseAsync(db => db.Servicos.AnyAsync(s => s.Nome == "Serviço inválido")));
    }

    [Fact]
    public async Task Customer_cannot_register_service()
    {
        using var customer = await LoginAsync();
        using var result = await customer.PostAsJsonAsync("/api/admin/servicos", new
        {
            categoriaServicoId = 1, nome = "Cadastro indevido", preco = 30, duracaoMinutos = 30
        }, TestContext.Current.CancellationToken);
        await AssertErrorAsync(result, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("ativo")]
    [InlineData("perfil")]
    public async Task Account_change_invalidates_an_already_issued_token(string change)
    {
        using var customer = await LoginAsync();
        await Factory.WithDatabaseAsync(async db =>
        {
            var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.ClientId);
            if (change == "ativo") user.Ativo = false;
            else user.TipoUsuario = "Admin";
            return await db.SaveChangesAsync();
        });
        using var result = await customer.GetAsync("/api/agendamentos/meus", TestContext.Current.CancellationToken);
        await AssertErrorAsync(result, HttpStatusCode.Unauthorized);
    }
}
