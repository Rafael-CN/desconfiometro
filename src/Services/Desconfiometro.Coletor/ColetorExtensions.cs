using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Contracts.V1;

namespace Desconfiometro.Coletor;

public static class ColetorExtensions
{
    /// <summary>Liga mensageria (publica <see cref="OfertaColetada"/>), configuração e o laço de coleta.</summary>
    public static IHostApplicationBuilder AddColetor(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddOptions<ColetorOptions>().BindConfiguration(ColetorOptions.Secao);
        builder.Services.AddSingleton<IPublicadorDeOfertas, PublicadorWolverine>();
        builder.Services.AddHostedService<ColetaWorker>();

        return builder.AddMensageria("coletor", typeof(ColetorExtensions).Assembly, m => m.Publica<OfertaColetada>());
    }
}