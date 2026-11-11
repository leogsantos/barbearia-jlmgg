using System.Net;
using System.Text;

namespace BarberShop.Tests;

public sealed class HttpContractTests : ApiTestBase
{
    [Theory]
    [InlineData("GET", "/api/nao-existe", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/auth/login", HttpStatusCode.MethodNotAllowed)]
    [InlineData("POST", "/api/auth/login", HttpStatusCode.UnsupportedMediaType)]
    public async Task Routing_and_content_errors_follow_the_json_error_format(string method, string path, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
            request.Content = new StringContent("email=cliente", Encoding.UTF8, "text/plain");
        using var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        await AssertErrorAsync(response, status);
    }
}
