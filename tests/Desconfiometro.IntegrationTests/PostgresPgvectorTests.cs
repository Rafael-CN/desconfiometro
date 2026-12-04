using Npgsql;
using Testcontainers.PostgreSql;

namespace Desconfiometro.IntegrationTests;

/// <summary>Garante que a imagem usada no AppHost tem a extensão pgvector disponível.</summary>
public class PostgresPgvectorTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync()
    {
        await _postgres.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Extensao_vector_pode_ser_criada()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync(ct);

        await using var cria = new NpgsqlCommand("CREATE EXTENSION IF NOT EXISTS vector", conexao);
        await cria.ExecuteNonQueryAsync(ct);
        await using var consulta = new NpgsqlCommand("SELECT '[1,2,3]'::vector <-> '[1,2,4]'::vector", conexao);
        var distancia = Convert.ToDouble(await consulta.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(1d, distancia, 5);
    }
}
