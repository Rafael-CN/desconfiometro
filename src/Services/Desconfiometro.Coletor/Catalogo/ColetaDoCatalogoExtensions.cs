using Desconfiometro.Coleta;
using Desconfiometro.Coleta.JsonLd;
using Microsoft.Extensions.Options;

namespace Desconfiometro.Coletor.Catalogo;

public static class ColetaDoCatalogoExtensions
{
    /// <summary>
    /// Liga a coleta diária do catálogo quando <c>Coletor:Catalogo:Ativo</c> é verdadeiro. A fonte é o JSON-LD de
    /// página (ADR 0005), registrada só para o catálogo: não entra no laço geral do <see cref="ColetaWorker"/>.
    /// </summary>
    public static IHostApplicationBuilder AddColetaDoCatalogo(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOptions<ColetaDoCatalogoOptions>().BindConfiguration(ColetaDoCatalogoOptions.Secao)
            .PostConfigure(o => o.AplicarPadroes())
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<ColetaDoCatalogoOptions>, ValidarColetaDoCatalogoOptions>();

        if (!builder.Configuration.GetValue<bool>($"{ColetaDoCatalogoOptions.Secao}:Ativo"))
        {
            return builder;
        }

        // A fonte já repete o que é transitório e respeita Retry-After; o retry padrão do HttpClient multiplicaria
        // as requisições à loja. RemoveAllResilienceHandlers ainda é experimental (EXTEXP0001) no pacote de resiliência.
#pragma warning disable EXTEXP0001
        builder.Services.AddClienteJsonLd().RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        builder.Services.AddKeyedTransient<IItemPriceSource>(ColetaDoCatalogo.ChaveDaFonte, (sp, _) => sp.GetRequiredService<FonteJsonLd>());
        builder.Services.AddSingleton(sp => new ColetaDoCatalogo(
            sp.GetRequiredKeyedService<IItemPriceSource>(ColetaDoCatalogo.ChaveDaFonte),
            sp.GetRequiredService<IPublicadorDeOfertas>(),
            sp.GetRequiredService<IOptions<ColetaDoCatalogoOptions>>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<ColetaDoCatalogo>>()));
        builder.Services.AddHostedService<ColetaDoCatalogoWorker>();
        return builder;
    }
}
