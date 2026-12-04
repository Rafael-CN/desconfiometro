namespace Desconfiometro.Coleta.Contrato;

/// <summary>
/// Suite de contrato para fontes por item. Herde, implemente os métodos abstratos e os testes vêm junto:
/// <code>public sealed class MinhaFonteContrato : ContratoDeFonteDeItem { ... }</code>
/// </summary>
public abstract class ContratoDeFonteDeItem
{
    /// <summary>Fonte saudável, apontando para dados de teste (sem rede real, de preferência).</summary>
    protected abstract IItemPriceSource CriarFonte();

    /// <summary>Um item que a fonte saudável sabe coletar.</summary>
    protected abstract ItemMonitorado ItemConhecido { get; }

    /// <summary>Fonte que, ao coletar <see cref="ItemConhecido"/>, falha do jeito pedido.</summary>
    protected abstract IItemPriceSource CriarFonteComFalha(FalhaDaFonte falha);

    [Fact]
    public void Id_e_estavel_nao_vazio_minusculo_e_sem_espacos() =>
        VerificadorDeContrato.VerificarId(CriarFonte());

    [Fact]
    public Task Coleta_devolve_ofertas_validas() =>
        VerificadorDeContrato.VerificarColetaDeItemAsync(CriarFonte(), ItemConhecido);

    [Fact]
    public Task Token_cancelado_lanca_OperationCanceledException() =>
        VerificadorDeContrato.VerificarCancelamentoDeItemAsync(CriarFonte(), ItemConhecido);

    [Theory]
    [InlineData(FalhaDaFonte.FonteIndisponivel)]
    [InlineData(FalhaDaFonte.ItemIndisponivel)]
    [InlineData(FalhaDaFonte.Bloqueada)]
    public Task Falha_esperada_vira_resultado_tipado_sem_excecao(FalhaDaFonte falha) =>
        VerificadorDeContrato.VerificarFalhaDeItemAsync(CriarFonteComFalha(falha), ItemConhecido, falha);
}

/// <summary>Suite de contrato para fontes de feed. Mesmo uso de <see cref="ContratoDeFonteDeItem"/>.</summary>
public abstract class ContratoDeFonteDeFeed
{
    protected abstract IFeedPriceSource CriarFonte();

    /// <summary>Fonte cujo feed falha do jeito pedido, ao ser lido.</summary>
    protected abstract IFeedPriceSource CriarFonteComFalha(FalhaDaFonte falha);

    [Fact]
    public void Id_e_estavel_nao_vazio_minusculo_e_sem_espacos() =>
        VerificadorDeContrato.VerificarId(CriarFonte());

    [Fact]
    public Task Feed_emite_ofertas_validas() =>
        VerificadorDeContrato.VerificarOfertasDoFeedAsync(CriarFonte());

    [Fact]
    public Task Cancelar_encerra_o_feed() =>
        VerificadorDeContrato.VerificarCancelamentoDoFeedAsync(CriarFonte());

    [Theory]
    [InlineData(FalhaDaFonte.FonteIndisponivel)]
    [InlineData(FalhaDaFonte.Bloqueada)]
    public Task Falha_esperada_vira_FonteException_tipada(FalhaDaFonte falha) =>
        VerificadorDeContrato.VerificarFalhaDoFeedAsync(CriarFonteComFalha(falha), falha);
}