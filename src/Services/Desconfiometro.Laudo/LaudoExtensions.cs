using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Contracts.V1;
using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine.EntityFrameworkCore;

namespace Desconfiometro.Laudo;

public static class LaudoExtensions
{
    /// <summary>
    /// Liga banco (schema <c>laudo</c>), motor e mensageria do serviço de laudo. O <see cref="ILaudoEngine"/> padrão é o
    /// <see cref="MotorDeReferencia"/> (ADR 0004); para trocar, registre outro <see cref="ILaudoEngine"/> no DI
    /// (antes ou depois desta chamada).
    /// </summary>
    public static IHostApplicationBuilder AddLaudo(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var banco = builder.Configuration.GetConnectionString(MensageriaExtensions.ConexaoBanco)
            ?? throw new InvalidOperationException($"Connection string '{MensageriaExtensions.ConexaoBanco}' ausente.");

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<ILaudoEngine, MotorDeReferencia>();
        builder.Services.AddDbContextWithWolverineIntegration<LaudoDbContext>(
            o => o.UseNpgsql(banco), LaudoDbContext.Schema);

        return builder.AddMensageria(
            "laudo",
            typeof(LaudoExtensions).Assembly,
            m => m.Consome<PrecoRegistrado>().Publica<LaudoEmitido>());
    }
}
