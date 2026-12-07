using System.Net;
using System.Text;

namespace Desconfiometro.Coleta.JsonLd.Tests;

internal static class Fixtures
{
    public static string Ler(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{nome}.html"));
}

/// <summary>Handler que responde por função, sem rede. Conta as chamadas.</summary>
internal sealed class HandlerFalso(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
{
    public int Chamadas { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Chamadas++;
        return Task.FromResult(responder(request, Chamadas));
    }

    public static HttpResponseMessage Html(string html) =>
        new(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") };

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);
}
