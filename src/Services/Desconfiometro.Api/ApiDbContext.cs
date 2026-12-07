using Microsoft.EntityFrameworkCore;

namespace Desconfiometro.Api;

/// <summary>
/// Banco da API: schema <c>api</c> com a watchlist. Laudos não são lidos daqui: pertencem ao serviço de laudo.
/// </summary>
public sealed class ApiDbContext(DbContextOptions<ApiDbContext> opcoes) : DbContext(opcoes)
{
    public const string Schema = "api";

    public DbSet<ItemObservado> Itens => Set<ItemObservado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<ItemObservado>(e =>
        {
            e.ToTable("itens_observados");
            e.HasKey(i => i.ItemId);
            e.Property(i => i.ItemId).ValueGeneratedNever();
            e.Property(i => i.Nome).IsRequired();
        });
    }
}

/// <summary>Um item da watchlist.</summary>
public sealed class ItemObservado
{
    public Guid ItemId { get; set; }

    public string Nome { get; set; } = "";

    public DateTimeOffset CadastradoEm { get; set; }
}
