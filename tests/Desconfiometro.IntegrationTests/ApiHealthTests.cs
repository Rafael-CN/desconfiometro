using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Desconfiometro.IntegrationTests;

public class ApiHealthTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_responde_200()
    {
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
