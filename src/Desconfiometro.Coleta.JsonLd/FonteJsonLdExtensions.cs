using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Desconfiometro.Coleta.JsonLd;

public static class FonteJsonLdExtensions
{
    /// <summary>Registra a fonte JSON-LD como <see cref="IPriceSource"/>, com HttpClient tipado.</summary>
    public static IServiceCollection AddFonteJsonLd(this IServiceCollection services, Action<FonteJsonLdOpcoes>? configurar = null)
    {
        services.AddClienteJsonLd(configurar);
        services.AddTransient<IPriceSource>(sp => sp.GetRequiredService<FonteJsonLd>());
        return services;
    }

    /// <summary>
    /// Registra só o <see cref="FonteJsonLd"/> com o HttpClient tipado, sem expor como <see cref="IPriceSource"/>: para
    /// quem usa a fonte por conta própria (o catálogo do Coletor) e não quer que ela entre no laço geral das fontes.
    /// </summary>
    public static IHttpClientBuilder AddClienteJsonLd(this IServiceCollection services, Action<FonteJsonLdOpcoes>? configurar = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var opcoes = new FonteJsonLdOpcoes();
        configurar?.Invoke(opcoes);

        services.TryAddSingleton(TimeProvider.System);
        return services.AddHttpClient<FonteJsonLd>(http =>
        {
            http.Timeout = Timeout.InfiniteTimeSpan; // o timeout por requisição é da própria fonte
            http.MaxResponseContentBufferSize = opcoes.TamanhoMaximoDaPagina;
        })
            // Lojas mandam gzip mesmo sem Accept-Encoding; sem descompressão o HTML chega ilegível.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
            .AddTypedClient((http, sp) => new FonteJsonLd(http, opcoes, sp.GetRequiredService<TimeProvider>()));
    }
}
