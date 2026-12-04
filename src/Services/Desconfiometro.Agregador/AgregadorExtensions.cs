using Desconfiometro.BuildingBlocks.Mensageria;
using Desconfiometro.Contracts.V1;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace Desconfiometro.Agregador;

public static class AgregadorExtensions
{
    /// <summary>Liga banco (schema <c>agregador</c>) e mensageria do Agregador.</summary>
    public static IHostApplicationBuilder AddAgregador(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var banco = builder.Configuration.GetConnectionString(MensageriaExtensions.ConexaoBanco)
            ?? throw new InvalidOperationException($"Connection string '{MensageriaExtensions.ConexaoBanco}' ausente.");

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddDbContextWithWolverineIntegration<AgregadorDbContext>(
            o => o.UseNpgsql(banco), AgregadorDbContext.Schema);

        return builder.AddMensageria(
            "agregador",
            typeof(AgregadorExtensions).Assembly,
            m => m.Consome<OfertaColetada>().Publica<PrecoRegistrado>());
    }
}
