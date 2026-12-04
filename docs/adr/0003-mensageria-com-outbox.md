# 0003. Mensageria com outbox

Status: aceito (2026-12-04, card D-011)

## Contexto

Os serviços se comunicam por eventos no RabbitMQ. Quem grava no banco e publica evento não pode perder a mensagem nem publicar algo que não foi gravado. A entrega é pelo menos uma vez, então o consumidor vê duplicata.

## Decisão

Eventos do fluxo principal (contratos em `src/Desconfiometro.Contracts`, namespace `V1`):

1. `OfertaColetada`
2. `PrecoRegistrado`
3. `LaudoEmitido`
4. `AlertaEnviado`

- **Biblioteca: Wolverine 6.67** (`WolverineFx.EntityFrameworkCore`, `.Postgresql`, `.RabbitMQ`, `.RuntimeCompilation`).
- **Outbox transacional:** o handler grava o dado e devolve o evento; o Wolverine confirma as duas coisas na mesma transação do EF Core (`AutoApplyTransactions`) e um despachante publica a partir da tabela de outbox no Postgres. Sem broker, a mensagem fica na tabela e sai quando ele volta.
- **Inbox durável** nos listeners, para o Wolverine não perder a mensagem recebida entre o broker e o handler.
- **Consumidor idempotente:** a chave de negócio do evento (`OfertaId`, no caso do Agregador) é chave primária da tabela do consumidor. A mesma oferta duas vezes grava uma vez e não publica de novo. O id do envelope não serve de chave, porque um reenvio do produtor gera outro.
- **Um schema por serviço:** as tabelas de outbox e inbox do Wolverine ficam no schema do próprio serviço, ao lado das tabelas do DbContext.
- **Nomes estáveis e versionamento:** cada evento leva `[Evento("nome", versao)]`. A exchange é `desconfiometro.{nome}.v{versao}` (fanout) e a fila de cada consumidor é `{servico}.{nome}.v{versao}`. Mudança incompatível vira namespace `V2`, exchange nova e convivência até os consumidores migrarem. Campo opcional novo entra na mesma versão.
- **Configuração comum** em `Desconfiometro.BuildingBlocks`: `builder.AddMensageria("servico", assembly, m => m.Consome<T>().Publica<U>())`, lendo as connection strings `rabbitmq` e `desconfiometro` que o Aspire injeta.

## Por que Wolverine

| Opção | Licença | Estado | Veredito |
|---|---|---|---|
| Wolverine | MIT | 6.67.0, publicado em 01/12/2026; ramo 5.x só com correções | Escolhida |
| MassTransit v8 | Apache-2.0 | Linha de manutenção. O anúncio da v9 dá o fim da manutenção oficial da v8 como "depois de 2026" | Descartada: nasceria com prazo de validade |
| MassTransit v9 | Comercial (Massient) | Atual | Descartada: licença paga |
| Outbox próprio com `RabbitMQ.Client` | MIT/Apache | n/a | Descartada: reimplementar despacho, retentativa, inbox e recuperação de conexão é código crítico sem ganho para o projeto |

O Wolverine tem outbox e inbox sobre EF Core e Postgres prontos, transporte RabbitMQ e licença MIT sem camada comercial para a biblioteca. A JasperFx vende só suporte e consultoria.

Fontes (consultadas em 04/12/2026):

- Wolverine, repositório oficial: https://github.com/JasperFx/wolverine (licença MIT; `main` na linha 6.x; suporte pago opcional da JasperFx). Release v6.67.0 e licença `MIT` conferidas pela API do GitHub.
- MassTransit, repositório oficial: https://github.com/MassTransit/MassTransit (licença Apache-2.0 na linha v8).
- MassTransit v9 comercial: https://masstransit.io/support/upgrade (redireciona para masstransit.massient.com): "MassTransit v9 is now a commercial product with full support".
- Fim da manutenção da v8: https://masstransit.io/introduction/v9-announcement, que informa "After 2026" (vi essa data pelo resumo do buscador; a página, ao ser aberta por leitor automático, não trouxe a tabela de datas, então conferir à mão se a decisão voltar a depender disso).

## Consequências

- Nenhum evento perdido e nenhum evento fantasma.
- Complexidade extra: tabelas de outbox, inbox e dead letters do Wolverine em cada schema, criadas na subida do serviço (`UseEntityFrameworkCoreWolverineManagedMigrations`, sem migrations do EF ainda).
- O Wolverine compila o código dos handlers na subida (`WolverineFx.RuntimeCompilation`, Roslyn). Pré-gerar com `codegen write` e `TypeLoadMode.Static` fica como melhoria de partida mais rápida.
- Convenção de handler do Wolverine (classe estática `...Handler` com método `Handle`) em vez de interface; a infraestrutura mora no BuildingBlocks, não nos serviços.
- Idempotência é responsabilidade de cada consumidor, por chave de negócio.
- Conferir a licença da versão fixada a cada atualização maior do Wolverine.
