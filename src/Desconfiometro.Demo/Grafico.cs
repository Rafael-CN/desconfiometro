using Desconfiometro.Domain;

namespace Desconfiometro.Demo;

/// <summary>Geometria do gráfico do histórico, calculada fora do markup para ficar testável.</summary>
public sealed record Grafico(
    string Linha,
    double AtualX,
    double AtualY,
    double? FaixaTopo,
    double? FaixaBase,
    double? DeY,
    IReadOnlyList<MarcaDoEixo> Marcas)
{
    public const double Largura = 720;
    public const double Altura = 260;
    public const double MargemEsquerda = 84;
    public const double MargemDireita = 24;
    public const double MargemTopo = 16;
    public const double MargemBase = 16;

    public static Grafico Montar(SeriePreco historico, Preco atual, FaixaDePreco? faixa, decimal? precoDe)
    {
        ArgumentNullException.ThrowIfNull(historico);

        var valores = historico.Select(p => p.Valor.Valor).Append(atual.Valor).ToList();
        if (faixa is not null)
        {
            valores.Add(faixa.Minimo.Valor);
            valores.Add(faixa.Maximo.Valor);
        }

        if (precoDe is { } de)
        {
            valores.Add(de);
        }

        var minimo = (double)valores.Min();
        var maximo = (double)valores.Max();
        var folga = Math.Max((maximo - minimo) * 0.08, maximo * 0.02);
        minimo = Math.Max(0, minimo - folga);
        maximo += folga;

        var areaX = Largura - MargemEsquerda - MargemDireita;
        var areaY = Altura - MargemTopo - MargemBase;
        var passos = Math.Max(historico.Count, 1);

        double X(int indice) => MargemEsquerda + (areaX * indice / passos);
        double Y(double valor) => MargemTopo + (areaY * (maximo - valor) / (maximo - minimo));

        var linha = string.Join(' ', historico.Select((p, i) => $"{Formato.Svg(X(i))},{Formato.Svg(Y((double)p.Valor.Valor))}"));

        var marcas = Enumerable.Range(0, 4)
            .Select(i => minimo + ((maximo - minimo) * i / 3))
            .Select(v => new MarcaDoEixo(Y(v), Formato.Dinheiro((decimal)Math.Round(v))))
            .ToList();

        return new Grafico(
            linha,
            X(historico.Count),
            Y((double)atual.Valor),
            faixa is null ? null : Y((double)faixa.Maximo.Valor),
            faixa is null ? null : Y((double)faixa.Minimo.Valor),
            precoDe is { } d ? Y((double)d) : null,
            marcas);
    }
}

/// <summary>Uma linha de referência do eixo vertical.</summary>
public sealed record MarcaDoEixo(double Y, string Rotulo);
