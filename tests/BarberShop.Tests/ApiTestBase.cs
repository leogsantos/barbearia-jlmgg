using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace BarberShop.Tests;

public abstract class ApiTestBase : IAsyncLifetime
{
    protected ApiFactory Factory { get; } = new();
    protected HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Client = Factory.CreateClient(new() { AllowAutoRedirect = false });
        await Factory.InitializeDatabaseAsync();
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }

    protected async Task<HttpClient> LoginAsync(string email = TestData.ClientEmail, string password = TestData.Password)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        var token = body.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        var authenticated = Factory.CreateClient(new() { AllowAutoRedirect = false });
        authenticated.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return authenticated;
    }

    protected DateTime FutureLocalDate => Factory.Clock.GetUtcNow()
        .ToOffset(TimeSpan.FromHours(-3)).Date.AddDays(7).AddHours(14);

    protected Dictionary<string, object?> Appointment(DateTime? date = null, int service = 1, int barber = 1) => new()
    {
        ["servicoId"] = service,
        ["barbeiroId"] = barber,
        ["dataHora"] = date ?? FutureLocalDate,
        ["nomeCliente"] = "Cliente do agendamento",
        ["telefoneCliente"] = "11999999999",
        ["observacoes"] = "Observação de teste"
    };

    protected async Task<JsonElement> CreateAppointmentAsync(HttpClient client,
        Dictionary<string, object?>? request = null)
    {
        using var response = await client.PostAsJsonAsync("/api/agendamentos", request ?? Appointment());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        return await JsonAsync(response);
    }

    protected async Task<string> RequestResetAsync(string email = TestData.ClientEmail)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/esqueci-senha", new { email });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Factory.Emails.LastCodeFor(email);
    }

    protected static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    protected static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("erro").GetString()));
    }

    protected static void AssertNoSensitiveFields(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                var name = property.Name.ToLowerInvariant();
                Assert.DoesNotContain("senha", name);
                Assert.DoesNotContain("hash", name);
                Assert.DoesNotContain("codigoredefinicao", name);
                AssertNoSensitiveFields(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray()) AssertNoSensitiveFields(item);
    }
}
