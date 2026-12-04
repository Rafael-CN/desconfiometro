using System.Reflection;
using Desconfiometro.Contracts;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace Desconfiometro.BuildingBlocks.Mensageria;

/// <summary>Liga mensageria (RabbitMQ) e outbox/inbox transacional (Postgres + EF Core) com Wolverine.</summary>
public static class MensageriaExtensions
{
    public const string ConexaoRabbit = "rabbitmq";
    public const string ConexaoBanco = "desconfiometro";

    /// <summary>
    /// Uso: <c>builder.AddMensageria("agregador", typeof(Program).Assembly, m =&gt; m.Consome&lt;OfertaColetada&gt;().Publica&lt;PrecoRegistrado&gt;());</c>.
    /// Lê as connection strings <c>rabbitmq</c> e <c>desconfiometro</c> que o Aspire injeta. As tabelas do Wolverine
    /// (outbox e inbox) ficam no schema do serviço, o mesmo do DbContext, para a gravação e o evento irem na mesma transação.
    /// </summary>
    public static IHostApplicationBuilder AddMensageria(
        this IHostApplicationBuilder builder,
        string servico,
        Assembly assemblyDosHandlers,
        Action<MensageriaConfiguracao> configurar)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(servico);
        ArgumentNullException.ThrowIfNull(configurar);

        var rabbit = builder.Configuration.GetConnectionString(ConexaoRabbit)
            ?? throw new InvalidOperationException($"Connection string '{ConexaoRabbit}' ausente.");
        var banco = builder.Configuration.GetConnectionString(ConexaoBanco)
            ?? throw new InvalidOperationException($"Connection string '{ConexaoBanco}' ausente.");

        var configuracao = new MensageriaConfiguracao(servico);
        configurar(configuracao);

        builder.UseWolverine(opcoes =>
        {
            opcoes.ServiceName = servico;
            opcoes.ApplicationAssembly = assemblyDosHandlers;
            opcoes.Discovery.IncludeAssembly(assemblyDosHandlers);

            opcoes.PersistMessagesWithPostgresql(banco, servico);
            opcoes.UseEntityFrameworkCoreTransactions();
            opcoes.UseEntityFrameworkCoreWolverineManagedMigrations();
            opcoes.Policies.AutoApplyTransactions();
            opcoes.Policies.UseDurableInboxOnAllListeners();
            opcoes.Policies.UseDurableOutboxOnAllSendingEndpoints();

            var transporte = opcoes.UseRabbitMq(new Uri(rabbit)).AutoProvision();
            configuracao.Aplicar(opcoes, transporte);

            opcoes.Services.AddResourceSetupOnStartup();
        });

        return builder;
    }
}

/// <summary>Declara o que o serviço consome e publica. Nomes de exchange e fila vêm do <see cref="EventoAttribute"/>.</summary>
public sealed class MensageriaConfiguracao(string servico)
{
    private readonly List<Action<WolverineOptions, Wolverine.RabbitMQ.Internal.RabbitMqTransportExpression>> _passos = [];

    /// <summary>O serviço escuta a própria fila do evento, ligada à exchange dele.</summary>
    public MensageriaConfiguracao Consome<T>()
    {
        var evento = LerEvento(typeof(T));
        _passos.Add((opcoes, rabbit) =>
        {
            var fila = evento.Fila(servico);
            rabbit.BindExchange(evento.Exchange, ExchangeType.Fanout).ToQueue(fila);
            opcoes.ListenToRabbitQueue(fila);
        });
        return this;
    }

    /// <summary>O serviço publica o evento na exchange dele, pela outbox.</summary>
    public MensageriaConfiguracao Publica<T>()
    {
        var evento = LerEvento(typeof(T));
        _passos.Add((opcoes, rabbit) =>
        {
            rabbit.DeclareExchange(evento.Exchange, e => e.ExchangeType = ExchangeType.Fanout);
            opcoes.PublishMessage<T>().ToRabbitExchange(evento.Exchange);
        });
        return this;
    }

    internal void Aplicar(WolverineOptions opcoes, Wolverine.RabbitMQ.Internal.RabbitMqTransportExpression rabbit)
    {
        foreach (var passo in _passos)
        {
            passo(opcoes, rabbit);
        }
    }

    private static EventoAttribute LerEvento(Type tipo) =>
        tipo.GetCustomAttribute<EventoAttribute>()
        ?? throw new InvalidOperationException($"{tipo.FullName} não tem [Evento].");
}
