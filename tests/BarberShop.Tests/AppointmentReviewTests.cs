using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class AppointmentReviewTests : ApiTestBase
{
    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    public async Task Servico_sem_duracao_positiva_nao_cria_reserva(int duracao)
    {
        await Factory.WithDatabaseAsync(async db =>
        {
            var servico = await db.Servicos.SingleAsync(s => s.ServicoId == 1);
            servico.DuracaoMinutos = duracao;
            return await db.SaveChangesAsync();
        });
        using var cliente = await LoginAsync();

        using var resposta = await cliente.PostAsJsonAsync("/api/agendamentos", Appointment());

        await AssertErrorAsync(resposta, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Data_no_limite_do_tipo_retorna_validacao_em_vez_de_estourar_a_soma_da_duracao()
    {
        using var cliente = await LoginAsync();

        // A data sozinha é representável; somar os 45 minutos do serviço não é.
        // O resultado precisa ser um erro de entrada e não uma exceção interna 500.
        using var resposta = await cliente.PostAsJsonAsync("/api/agendamentos", Appointment(DateTime.MaxValue));

        await AssertErrorAsync(resposta, HttpStatusCode.BadRequest);
        Assert.Equal(0, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Reserva_que_comeca_antes_detecta_sobreposicao_e_aceita_terminar_no_inicio_da_outra()
    {
        using var primeiro = await LoginAsync();
        await CreateAppointmentAsync(primeiro); // Atendimento existente das 14:00 às 14:45.
        using var segundo = await LoginAsync(TestData.OtherClientEmail);

        using var sobreposta = await segundo.PostAsJsonAsync("/api/agendamentos",
            Appointment(FutureLocalDate.AddMinutes(-15), service: 2)); // 13:45–14:15 cruza o existente.
        await AssertErrorAsync(sobreposta, HttpStatusCode.Conflict);

        // O contato exato entre os extremos é permitido nos dois sentidos do intervalo.
        await CreateAppointmentAsync(segundo, Appointment(FutureLocalDate.AddMinutes(-30), service: 2));
        Assert.Equal(2, await Factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Atendimento_concluido_nao_pode_ser_reaberto_nem_cancelado()
    {
        using var cliente = await LoginAsync();
        var criado = await CreateAppointmentAsync(cliente);
        var id = criado.GetProperty("agendamentoId").GetInt32();
        await Factory.WithDatabaseAsync(async db =>
        {
            var agendamento = await db.Agendamentos.SingleAsync(a => a.AgendamentoId == id);
            agendamento.Status = "Concluido";
            return await db.SaveChangesAsync();
        });

        using var alteracao = await cliente.PutAsJsonAsync($"/api/agendamentos/{id}",
            Appointment(FutureLocalDate.AddDays(1)));
        using var cancelamento = await cliente.PostAsync($"/api/agendamentos/{id}/cancelar", null);

        await AssertErrorAsync(alteracao, HttpStatusCode.Conflict);
        await AssertErrorAsync(cancelamento, HttpStatusCode.Conflict);
        var salvo = await Factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal("Concluido", salvo.Status);
        Assert.Equal(FutureLocalDate, salvo.DataHora);
    }
}

public sealed class WebAppointmentReviewTests
{
    [Theory]
    [InlineData("Cancelado")]
    [InlineData("Concluido")]
    public async Task Tela_antiga_exibe_somente_confirmados_e_conserva_os_demais_no_historico(string estadoFinal)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var cliente = factory.CreateBrowser();
        await LoginWebAsync(cliente, TestData.ClientEmail);
        var data = DataFutura(factory);
        var encerradoId = await CriarLegadoAsync(factory, cliente, DadosLegados(data));
        var ativoId = await CriarLegadoAsync(factory, cliente, DadosLegados(data.AddHours(2)));
        await factory.WithDatabaseAsync(async db =>
        {
            var encerrado = await db.Agendamentos.SingleAsync(a => a.AgendamentoId == encerradoId);
            encerrado.Status = estadoFinal;
            return await db.SaveChangesAsync();
        });

        // booking.js fixa o rótulo "Confirmado"; um concluído não pode reaparecer
        // nessa projeção como se fosse uma reserva ainda ativa.
        using var resposta = await cliente.GetAsync("/Agendamentoes/MeusAgendamentos");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var item = Assert.Single((await JsonWebAsync(resposta)).EnumerateArray().ToArray());
        Assert.Equal(ativoId, item.GetProperty("id").GetInt32());
        Assert.Equal("Corte web", item.GetProperty("service").GetString());
        Assert.Equal(40m, item.GetProperty("price").GetDecimal());

        var historico = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().ToListAsync());
        Assert.Equal(2, historico.Count);
        Assert.Equal(estadoFinal, historico.Single(a => a.AgendamentoId == encerradoId).Status);
    }

    [Fact]
    public async Task Json_legado_nao_controla_proprietario_preco_estado_ou_data_de_criacao()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var cliente = factory.CreateBrowser();
        await LoginWebAsync(cliente, TestData.ClientEmail);
        var data = DataFutura(factory);
        var cadastro = DadosLegados(data);
        cadastro["agendamentoId"] = 999999;
        cadastro["usuarioId"] = TestData.OtherClientId;
        cadastro["valorTotal"] = 0.01m;
        cadastro["status"] = "Concluido";
        cadastro["dataCriacao"] = new DateTime(2000, 1, 1);

        var id = await CriarLegadoAsync(factory, cliente, cadastro);
        var criado = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.NotEqual(999999, id);
        Assert.Equal(TestData.ClientId, criado.UsuarioId);
        Assert.Equal("Confirmado", criado.Status);
        Assert.Equal(40m, criado.ValorTotal);
        Assert.NotEqual(new DateTime(2000, 1, 1), criado.DataCriacao);

        var alteracao = DadosLegados(data.AddHours(1));
        alteracao["agendamentoId"] = id;
        alteracao["usuarioId"] = TestData.OtherClientId;
        alteracao["valorTotal"] = null;
        alteracao["status"] = "Cancelado";
        alteracao["dataCriacao"] = new DateTime(2000, 1, 1);
        using var resposta = await cliente.PostAsJsonAsync("/Agendamentoes/AtualizarAgendamento", alteracao);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.True((await JsonWebAsync(resposta)).GetProperty("ok").GetBoolean());
        var salvo = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id));
        Assert.Equal(data.AddHours(1), salvo.DataHora);
        Assert.Equal(TestData.ClientId, salvo.UsuarioId);
        Assert.Equal("Confirmado", salvo.Status);
        Assert.Equal(40m, salvo.ValorTotal);
        Assert.Equal(criado.DataCriacao, salvo.DataCriacao);
    }

    [Fact]
    public async Task Cancelamento_legado_exige_proprietario_e_preserva_linha_apos_repeticao()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var cliente = factory.CreateBrowser();
        await LoginWebAsync(cliente, TestData.ClientEmail);
        var id = await CriarLegadoAsync(factory, cliente, DadosLegados(DataFutura(factory)));
        using var outro = factory.CreateBrowser();
        await LoginWebAsync(outro, TestData.OtherClientEmail);

        using var negado = await outro.PostAsync($"/Agendamentoes/DeleteApi?id={id}", null);
        Assert.Equal(HttpStatusCode.Forbidden, negado.StatusCode);
        Assert.False((await JsonWebAsync(negado)).GetProperty("ok").GetBoolean());
        using var cancelado = await cliente.PostAsync($"/Agendamentoes/DeleteApi?id={id}", null);
        using var repetido = await cliente.PostAsync($"/Agendamentoes/DeleteApi?id={id}", null);
        Assert.Equal(HttpStatusCode.OK, cancelado.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repetido.StatusCode);

        var salvo = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync());
        Assert.Equal(id, salvo.AgendamentoId);
        Assert.Equal(TestData.ClientId, salvo.UsuarioId);
        Assert.Equal("Cancelado", salvo.Status);
        using var lista = await cliente.GetAsync("/Agendamentoes/MeusAgendamentos");
        Assert.Empty((await JsonWebAsync(lista)).EnumerateArray().ToArray());
    }

    [Fact]
    public async Task Edicao_administrativa_nao_transfere_reserva_nem_aceita_campos_do_servidor()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var cliente = factory.CreateBrowser();
        await LoginWebAsync(cliente, TestData.ClientEmail);
        var data = DataFutura(factory);
        var id = await CriarLegadoAsync(factory, cliente, DadosLegados(data));
        var original = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync());
        using var administrador = factory.CreateBrowser();
        await LoginWebAsync(administrador, TestData.AdminEmail);
        var token = await LerAntiforgeryAsync(administrador, $"/Agendamentoes/Edit/{id}");

        using var resposta = await administrador.PostAsync($"/Agendamentoes/Edit/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["AgendamentoId"] = id.ToString(CultureInfo.InvariantCulture),
                ["UsuarioId"] = TestData.OtherClientId.ToString(CultureInfo.InvariantCulture),
                ["BarbeiroId"] = "1",
                ["ServicoId"] = "1",
                ["DataHora"] = data.AddHours(1).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                ["NomeCliente"] = "Contato alterado pela administração",
                ["TelefoneCliente"] = "11988888888",
                ["Observacoes"] = "Edição autorizada",
                ["Status"] = "Concluido",
                ["ValorTotal"] = "0.01",
                ["DataCriacao"] = "2000-01-01"
            }));

        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        var salvo = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync());
        Assert.Equal("Contato alterado pela administração", salvo.NomeCliente);
        Assert.Equal(data.AddHours(1), salvo.DataHora);
        Assert.Equal(TestData.ClientId, salvo.UsuarioId);
        Assert.Equal("Confirmado", salvo.Status);
        Assert.Equal(40m, salvo.ValorTotal);
        Assert.Equal(original.DataCriacao, salvo.DataCriacao);
    }

    private static DateTime DataFutura(WebFactory factory)
        => factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).Date.AddDays(7).AddHours(14);

    private static Dictionary<string, object?> DadosLegados(DateTime data) => new()
    {
        ["servicoId"] = 1,
        ["barbeiroId"] = 1,
        ["dataHora"] = data,
        ["nomeCliente"] = "Cliente da revisão Web",
        ["telefoneCliente"] = "11999999999",
        ["observacoes"] = "Reserva pelo formato legado"
    };

    private static async Task<int> CriarLegadoAsync(WebFactory factory, HttpClient cliente, Dictionary<string, object?> dados)
    {
        using var resposta = await cliente.PostAsJsonAsync("/Agendamentoes/CriarAgendamento", dados);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.True((await JsonWebAsync(resposta)).GetProperty("ok").GetBoolean());
        return await factory.WithDatabaseAsync(db => db.Agendamentos.MaxAsync(a => a.AgendamentoId));
    }

    private static async Task LoginWebAsync(HttpClient cliente, string email)
    {
        using var resposta = await cliente.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["usuario"] = email, ["senha"] = TestData.Password }));
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
    }

    private static async Task<string> LerAntiforgeryAsync(HttpClient cliente, string caminho)
    {
        using var resposta = await cliente.GetAsync(caminho);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var html = await resposta.Content.ReadAsStringAsync();
        var correspondencia = Regex.Match(html,
            "<input\\b(?=[^>]*\\bname=\"__RequestVerificationToken\")(?=[^>]*\\bvalue=\"([^\"]+)\")[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        Assert.True(correspondencia.Success, "O formulário precisa fornecer um token antifalsificação real.");
        return WebUtility.HtmlDecode(correspondencia.Groups[1].Value);
    }

    private static async Task<JsonElement> JsonWebAsync(HttpResponseMessage resposta)
    {
        using var documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
