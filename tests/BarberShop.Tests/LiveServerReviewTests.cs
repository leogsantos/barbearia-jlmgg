using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace BarberShop.Tests;

public sealed class LiveServerReviewTests
{
    [Fact]
    public async Task Api_starts_on_loopback_and_serves_login_and_appointments_over_real_http()
    {
        await using var factory = new ApiFactory();
        // A porta é escolhida pelo sistema e o servidor só aceita conexões locais.
        // O banco e o envio de e-mail continuam sendo os recursos isolados da factory.
        factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        factory.StartServer();
        await factory.InitializeDatabaseAsync();
        var addresses = factory.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!;
        var address = new Uri(Assert.Single(addresses.Addresses));
        Assert.True(address.IsLoopback);

        // Este HttpClient não usa o handler do TestServer: ele precisa passar pela
        // porta TCP do Kestrel. Isso confere a inicialização real do host HTTP.
        using var client = new HttpClient { BaseAddress = address };
        using var health = await client.GetAsync("/health", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        using var anonymous = await client.GetAsync("/api/agendamentos/meus", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = TestData.ClientEmail, senha = TestData.Password
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginBody = JsonDocument.Parse(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.RootElement.GetProperty("token").GetString());

        var date = factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).Date.AddDays(3).AddHours(14);
        using var created = await client.PostAsJsonAsync("/api/agendamentos", new
        {
            servicoId = 1, barbeiroId = 1, dataHora = date,
            nomeCliente = "Cliente HTTP", telefoneCliente = "11999999999"
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        using var listed = await client.GetAsync("/api/agendamentos/meus", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        using var listBody = JsonDocument.Parse(await listed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Single(listBody.RootElement.EnumerateArray());
    }
}
