using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Desconfiometro.Coleta.JsonLd;

public static class FonteJsonLdExtensions
{
    /// <summary>Registra a fonte JSON-LD como <see cref="IPriceSource"/>, com HttpClient tipado.</summary>
    public static IServiceCollection AddFonteJsonLd(this IServiceCollection services, Action<FonteJsonLdOpcoes>? configurar = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var opcoes = new FonteJsonLdOpcoes();
        configurar?.Invoke(opcoes);

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient<FonteJsonLd>(http =>
        {
            http.Timeout = Timeout.InfiniteTimeSpan; // o timeout por requisição é da própria fonte
            http.MaxResponseContentBufferSize = opcoes.TamanhoMaximoDaPagina;
        }).AddTypedClient((http, sp) => new FonteJsonLd(http, opcoes, sp.GetRequiredService<TimeProvider>()));
        services.AddTransient<IPriceSource>(sp => sp.GetRequiredService<FonteJsonLd>());
        return services;
    }
}
