using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Desconfiometro.Coleta.Fake;

public static class FontesFakeExtensions
{
    /// <summary>Registra <see cref="FonteFake"/> e <see cref="FonteFakeFeed"/> como <see cref="IPriceSource"/>.</summary>
    public static IServiceCollection AddFontesFake(this IServiceCollection services, FonteFakeOpcoes? opcoes = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPriceSource>(sp => new FonteFake(opcoes, sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IPriceSource>(sp => new FonteFakeFeed(opcoes, sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}