namespace Desconfiometro.Coleta;

/// <summary>Um produto que o usuário cadastrou para acompanhar. Os identificadores ajudam a fonte a achar o item certo.</summary>
/// <param name="Id">Identificador do item no Desconfiômetro.</param>
/// <param name="Nome">Nome dado pelo usuário.</param>
/// <param name="Url">Página que o usuário cadastrou, quando houver.</param>
/// <param name="Ean">Código de barras, quando conhecido.</param>
/// <param name="Sku">Código do produto na loja, quando conhecido.</param>
public sealed record ItemMonitorado(Guid Id, string Nome, Uri? Url = null, string? Ean = null, string? Sku = null);

/// <summary>Uma oferta como a fonte a leu, antes de qualquer casamento com item ou laudo.</summary>
/// <param name="Loja">Nome da loja que vende.</param>
/// <param name="Url">Endereço absoluto https do anúncio.</param>
/// <param name="Titulo">Título do anúncio.</param>
/// <param name="Preco">Preço atual, maior que zero.</param>
/// <param name="Moeda">Código ISO 4217 (ex.: <c>BRL</c>).</param>
/// <param name="ColetadaEm">Momento em que a fonte leu o preço.</param>
/// <param name="PrecoDe">Preço "de" anunciado (o riscado), quando houver.</param>
/// <param name="Ean">Código de barras, quando a fonte informa.</param>
/// <param name="Sku">Código do produto na loja, quando a fonte informa.</param>
public sealed record OfertaBruta(
    string Loja,
    Uri Url,
    string Titulo,
    decimal Preco,
    string Moeda,
    DateTimeOffset ColetadaEm,
    decimal? PrecoDe = null,
    string? Ean = null,
    string? Sku = null);

/// <summary>Falhas esperadas de uma fonte. O que não está aqui é bug da fonte, não falha dela.</summary>
public enum FalhaDaFonte
{
    /// <summary>A fonte está fora do ar, lenta ou devolveu erro de servidor. Tentar de novo depois costuma resolver.</summary>
    FonteIndisponivel = 1,

    /// <summary>O item não existe mais na fonte (anúncio removido, produto descontinuado).</summary>
    ItemIndisponivel = 2,

    /// <summary>A fonte recusou a consulta (limite de uso, captcha, bloqueio). Insistir piora.</summary>
    Bloqueada = 3,
}

/// <summary>Resultado de <see cref="IItemPriceSource.ColetarAsync"/>: ofertas, ou uma falha esperada.</summary>
public sealed record ResultadoColeta
{
    private ResultadoColeta(IReadOnlyList<OfertaBruta> ofertas, FalhaDaFonte? falha, string? detalhe, TimeSpan? tentarNovamenteApos)
    {
        Ofertas = ofertas;
        Falha = falha;
        Detalhe = detalhe;
        TentarNovamenteApos = tentarNovamenteApos;
    }

    /// <summary>Ofertas lidas. Vazia quando há <see cref="Falha"/>; também pode ser vazia sem falha (nada à venda).</summary>
    public IReadOnlyList<OfertaBruta> Ofertas { get; }

    /// <summary>A falha esperada, ou <c>null</c> quando a coleta deu certo.</summary>
    public FalhaDaFonte? Falha { get; }

    /// <summary>Texto curto para log. Nunca com segredo ou dado do usuário.</summary>
    public string? Detalhe { get; }

    /// <summary>Sugestão da fonte de quando tentar de novo (ex.: <c>Retry-After</c>).</summary>
    public TimeSpan? TentarNovamenteApos { get; }

    public bool Sucesso => Falha is null;

    public static ResultadoColeta Ok(IEnumerable<OfertaBruta> ofertas)
    {
        ArgumentNullException.ThrowIfNull(ofertas);
        return new([.. ofertas], null, null, null);
    }

    public static ResultadoColeta Falhou(FalhaDaFonte falha, string? detalhe = null, TimeSpan? tentarNovamenteApos = null) =>
        new([], falha, detalhe, tentarNovamenteApos);
}

/// <summary>
/// Falha esperada de uma fonte de feed (<see cref="IFeedPriceSource"/>). Fontes por item devolvem
/// <see cref="ResultadoColeta"/> em vez de lançar. Qualquer outra exceção que escape de uma fonte é bug dela.
/// </summary>
public sealed class FonteException : Exception
{
    public FonteException(FalhaDaFonte falha, string message, Exception? innerException = null, TimeSpan? tentarNovamenteApos = null)
        : base(message, innerException)
    {
        Falha = falha;
        TentarNovamenteApos = tentarNovamenteApos;
    }

    public FalhaDaFonte Falha { get; }

    public TimeSpan? TentarNovamenteApos { get; }
}