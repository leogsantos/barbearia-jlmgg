using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BarberShop.Contracts;
using BarberShop.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BarberShop.Tests;

public sealed class ApiIntegrationContractTests : ApiTestBase
{
    [Fact]
    public async Task Login_inclui_telefone_sem_remover_campos_ja_publicados()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new
        {
            email = TestData.ClientEmail, senha = TestData.Password
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("token").GetString()));
        Assert.True(body.GetProperty("expiraEm").GetDateTimeOffset() > Factory.Clock.GetUtcNow());
        var user = body.GetProperty("usuario");
        Assert.Equal(TestData.ClientId, user.GetProperty("usuarioId").GetInt32());
        Assert.Equal(TestData.ClientEmail, user.GetProperty("email").GetString());
        Assert.Equal("Cliente", user.GetProperty("tipoUsuario").GetString());
        Assert.Equal("11999999999", user.GetProperty("telefone").GetString());
        AssertNoSensitiveFields(body);
    }

    [Fact]
    public async Task Cadastro_tambem_devolve_telefone_no_dto_publico()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Cliente mobile", email = "mobile@tests.example", telefone = "11988887777", senha = TestData.Password
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("11988887777", body.GetProperty("telefone").GetString());
        Assert.Equal("Cliente", body.GetProperty("tipoUsuario").GetString());
        AssertNoSensitiveFields(body);
    }

    [Fact]
    public async Task Agendar_sem_contatos_usa_perfil_atual_do_usuario_autenticado()
    {
        using var owner = await LoginAsync();
        await UpdateProfileAsync("Nome atual do perfil", "11911112222");
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", WithoutContacts(), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await JsonAsync(response);
        Assert.Equal(TestData.ClientId, body.GetProperty("usuarioId").GetInt32());
        Assert.Equal("Nome atual do perfil", body.GetProperty("nomeCliente").GetString());
        Assert.Equal("11911112222", body.GetProperty("telefoneCliente").GetString());
        Assert.Equal(45m, body.GetProperty("valorTotal").GetDecimal());
        var id = body.GetProperty("agendamentoId").GetInt32();
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal("Nome atual do perfil", saved.NomeCliente);
        Assert.Equal("11911112222", saved.TelefoneCliente);
    }

    [Fact]
    public async Task Remarcar_sem_contatos_preserva_Maria_mesmo_apos_mudanca_no_perfil_de_Joao()
    {
        using var owner = await LoginAsync();
        await UpdateProfileAsync("João", "11911112222");
        var request = Appointment();
        request["nomeCliente"] = "Maria";
        request["telefoneCliente"] = "11955556666";
        var created = await CreateAppointmentAsync(owner, request);
        var id = created.GetProperty("agendamentoId").GetInt32();
        await UpdateProfileAsync("João atualizado", "11933334444");
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}",
            WithoutContacts(FutureLocalDate.AddDays(1)), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal(TestData.ClientId, body.GetProperty("usuarioId").GetInt32());
        Assert.Equal("Maria", body.GetProperty("nomeCliente").GetString());
        Assert.Equal("11955556666", body.GetProperty("telefoneCliente").GetString());
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal("Maria", saved.NomeCliente);
        Assert.Equal("11955556666", saved.TelefoneCliente);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Remarcar_com_contatos_nulos_ou_brancos_preserva_contato_gravado(string? contact)
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request["nomeCliente"] = "Maria";
        request["telefoneCliente"] = "11955556666";
        var created = await CreateAppointmentAsync(owner, request);
        var id = created.GetProperty("agendamentoId").GetInt32();
        var update = Appointment(FutureLocalDate.AddDays(1));
        update["nomeCliente"] = contact;
        update["telefoneCliente"] = contact;
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", update, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("Maria", body.GetProperty("nomeCliente").GetString());
        Assert.Equal("11955556666", body.GetProperty("telefoneCliente").GetString());
    }

    [Theory]
    [InlineData("nomeCliente")]
    [InlineData("telefoneCliente")]
    public async Task Remarcacao_com_um_contato_explicito_preserva_o_outro_da_reserva(string field)
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request["nomeCliente"] = "Maria";
        request["telefoneCliente"] = "11955556666";
        var created = await CreateAppointmentAsync(owner, request);
        var id = created.GetProperty("agendamentoId").GetInt32();
        await UpdateProfileAsync("João atualizado", "11933334444");
        var update = WithoutContacts(FutureLocalDate.AddDays(1));
        update[field] = field == "nomeCliente" ? "Maria atualizada" : "11977778888";
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", update, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal(field == "nomeCliente" ? "Maria atualizada" : "Maria", body.GetProperty("nomeCliente").GetString());
        Assert.Equal(field == "telefoneCliente" ? "11977778888" : "11955556666", body.GetProperty("telefoneCliente").GetString());
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal(body.GetProperty("nomeCliente").GetString(), saved.NomeCliente);
        Assert.Equal(body.GetProperty("telefoneCliente").GetString(), saved.TelefoneCliente);
    }

    [Fact]
    public async Task Administrador_ao_remarcar_para_terceiro_preserva_contato_da_reserva()
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request["nomeCliente"] = "Maria";
        request["telefoneCliente"] = "11955556666";
        var created = await CreateAppointmentAsync(owner, request);
        var id = created.GetProperty("agendamentoId").GetInt32();
        var updated = await Factory.WithDatabaseAsync(db => new AgendamentoService(db, Factory.Clock).AtualizarAsync(
            id, TestData.AdminId, new AgendamentoRequest
            {
                ServicoId = 1, BarbeiroId = 1, DataHora = FutureLocalDate.AddDays(1)
            }, administrador: true, ct: TestContext.Current.CancellationToken));
        Assert.Equal(TestData.ClientId, updated.UsuarioId);
        Assert.Equal("Maria", updated.NomeCliente);
        Assert.Equal("11955556666", updated.TelefoneCliente);
        var saved = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal(TestData.ClientId, saved.UsuarioId);
        Assert.Equal("Maria", saved.NomeCliente);
        Assert.Equal("11955556666", saved.TelefoneCliente);
    }

    [Fact]
    public async Task Contatos_explicitos_dos_clientes_legados_sao_preservados()
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request["nomeCliente"] = "Contato explícito";
        request["telefoneCliente"] = "11955556666";
        var created = await CreateAppointmentAsync(owner, request);
        Assert.Equal("Contato explícito", created.GetProperty("nomeCliente").GetString());
        Assert.Equal("11955556666", created.GetProperty("telefoneCliente").GetString());
        var id = created.GetProperty("agendamentoId").GetInt32();
        request["nomeCliente"] = "Outro contato explícito";
        request["telefoneCliente"] = "11977778888";
        using var response = await owner.PutAsJsonAsync($"/api/agendamentos/{id}", request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("Outro contato explícito", body.GetProperty("nomeCliente").GetString());
        Assert.Equal("11977778888", body.GetProperty("telefoneCliente").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Contatos_nulos_ou_vazios_tambem_usam_o_perfil(string? contact)
    {
        using var owner = await LoginAsync();
        var request = Appointment();
        request["nomeCliente"] = contact;
        request["telefoneCliente"] = contact;
        var created = await CreateAppointmentAsync(owner, request);
        Assert.Equal($"Cliente {TestData.ClientId}", created.GetProperty("nomeCliente").GetString());
        Assert.Equal("11999999999", created.GetProperty("telefoneCliente").GetString());
    }

    [Fact]
    public async Task Apenas_o_contato_omitido_e_preenchido_pelo_perfil()
    {
        using var owner = await LoginAsync();
        var request = WithoutContacts();
        request["nomeCliente"] = "Nome explícito";
        var created = await CreateAppointmentAsync(owner, request);
        Assert.Equal("Nome explícito", created.GetProperty("nomeCliente").GetString());
        Assert.Equal("11999999999", created.GetProperty("telefoneCliente").GetString());
    }

    [Theory]
    [InlineData("nomeCliente", 101)]
    [InlineData("telefoneCliente", 21)]
    public async Task Contato_opcional_ainda_respeita_limites_de_tamanho(string field, int length)
    {
        using var owner = await LoginAsync();
        var request = WithoutContacts();
        request[field] = new string('x', length);
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", request, TestContext.Current.CancellationToken);
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Perfil_sem_contato_nao_grava_reserva_incompleta()
    {
        using var owner = await LoginAsync();
        await UpdateProfileAsync("Cliente sem telefone", "");
        using var response = await owner.PostAsJsonAsync("/api/agendamentos", WithoutContacts(), TestContext.Current.CancellationToken);
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Theory]
    [InlineData("/api/categorias", new[] { "id", "nome", "icone" })]
    [InlineData("/api/servicos", new[] { "id", "nome", "categoriaId", "categoria", "preco", "duracaoMinutos" })]
    [InlineData("/api/barbeiros", new[] { "id", "nome", "iniciais" })]
    public async Task Catalogos_integrados_sao_publicos_e_devolvem_apenas_dtos(string path, string[] expectedFields)
    {
        using var response = await Client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.NotEmpty(body.EnumerateArray().ToArray());
        foreach (var item in body.EnumerateArray())
            Assert.Equal(expectedFields.Order(), item.EnumerateObject().Select(property => property.Name).Order());
        AssertNoSensitiveFields(body);
    }

    [Fact]
    public async Task Swagger_em_development_documenta_endpoints_integrados_e_token_bearer()
    {
        await using var docs = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Database:ApplyMigrations"] = "false" }));
        });
        using var browser = docs.CreateClient(new() { AllowAutoRedirect = false });
        using var specification = await browser.GetAsync("/swagger/v1/swagger.json", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, specification.StatusCode);
        var body = await JsonAsync(specification);
        var paths = body.GetProperty("paths");
        foreach (var path in new[] { "/api/auth/login", "/api/auth/cadastro", "/api/auth/esqueci-senha", "/api/auth/redefinir-senha",
                     "/api/agendamentos", "/api/agendamentos/meus", "/api/agendamentos/{id}", "/api/agendamentos/{id}/cancelar",
                     "/api/categorias", "/api/servicos", "/api/barbeiros" })
            Assert.True(paths.TryGetProperty(path, out _), $"Endpoint ausente no Swagger: {path}");
        var security = body.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", security.GetProperty("type").GetString());
        Assert.Equal("bearer", security.GetProperty("scheme").GetString());

        var schemas = body.GetProperty("components").GetProperty("schemas");
        foreach (var schema in new[] { "LoginResponse", "UsuarioResponse", "MensagemResponse", "ErroResponse", "AgendamentoResponse" })
            AssertNoSensitiveFields(schemas.GetProperty(schema));
        Assert.True(schemas.GetProperty("UsuarioResponse").GetProperty("properties").TryGetProperty("telefone", out _));
        AssertResponse(paths, "/api/auth/login", "post", "200", "LoginResponse");
        AssertResponse(paths, "/api/auth/login", "post", "400", "ErroResponse");
        AssertResponse(paths, "/api/auth/login", "post", "401", "ErroResponse");
        AssertResponse(paths, "/api/auth/cadastro", "post", "201", "UsuarioResponse");
        AssertResponse(paths, "/api/auth/cadastro", "post", "409", "ErroResponse");
        AssertResponse(paths, "/api/auth/esqueci-senha", "post", "200", "MensagemResponse");
        AssertResponse(paths, "/api/auth/redefinir-senha", "post", "200", "MensagemResponse");
        AssertResponse(paths, "/api/auth/redefinir-senha", "post", "400", "ErroResponse");
        AssertResponse(paths, "/api/agendamentos", "post", "201", "AgendamentoResponse");
        foreach (var code in new[] { "400", "401", "403", "404", "409", "500" })
            AssertResponse(paths, "/api/agendamentos", "post", code, "ErroResponse");
        AssertResponse(paths, "/api/agendamentos/{id}", "put", "200", "AgendamentoResponse");
        var cancelled = paths.GetProperty("/api/agendamentos/{id}/cancelar").GetProperty("post").GetProperty("responses").GetProperty("204");
        Assert.False(cancelled.TryGetProperty("content", out _));
        using var page = await browser.GetAsync("/swagger/index.html", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("id=\"swagger-ui\"", html);
        Assert.Contains("src=\"./swagger-ui-bundle.js\"", html);
        using var bundle = await browser.GetAsync("/swagger/swagger-ui-bundle.js", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, bundle.StatusCode);
        Assert.Equal("text/javascript", bundle.Content.Headers.ContentType?.MediaType);
    }

    private static void AssertResponse(JsonElement paths, string path, string method, string status, string schema)
    {
        var response = paths.GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty(status);
        var reference = response.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
        Assert.Equal($"#/components/schemas/{schema}", reference);
    }

    private Dictionary<string, object?> WithoutContacts(DateTime? date = null)
    {
        var request = Appointment(date);
        request.Remove("nomeCliente");
        request.Remove("telefoneCliente");
        return request;
    }

    private Task<int> UpdateProfileAsync(string name, string phone) => Factory.WithDatabaseAsync(async db =>
    {
        var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.ClientId);
        user.Nome = name;
        user.Telefone = phone;
        return await db.SaveChangesAsync();
    });
}
