# Desconfiômetro

[![CI](https://github.com/Rafael-CN/desconfiometro/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Rafael-CN/desconfiometro/actions/workflows/ci.yml)

> **Resumo (pt-BR).** O Desconfiômetro diz se uma promoção é real: compara o preço de agora com o histórico do produto e emite um laudo. Este repositório tem a solução .NET completa (serviços, mensageria com outbox, testes de integração) e um motor de laudo de referência. O motor de produção fica num repositório privado. Demo: https://desconfiometro.vercel.app

## The problem

Online sales often show an inflated "was" price, so the discount looks bigger than it is. Desconfiômetro compares the current price with the product's own history and issues a report that says whether the price is actually low.

## Demo

https://desconfiometro.vercel.app

A static Blazor WebAssembly site. It runs the open reference engine in the browser on synthetic price series, and also accepts a price list typed by the user. No server, no collected data ([ADR 0006](docs/adr/0006-demo-estatica.md)).

## Architecture

Six .NET services, orchestrated locally by .NET Aspire. They exchange versioned events through RabbitMQ. One Postgres database, one schema per service.

```mermaid
flowchart LR
    coletor -->|OfertaColetada v1| agregador
    agregador -->|PrecoRegistrado v1| laudo
    laudo -.->|LaudoEmitido v1, no consumer yet| notificador
    api -->|HTTP: latest report| laudo
    painel -.->|planned| api

    subgraph pg [PostgreSQL, one schema per service]
        s_col[(coletor: outbox)]
        s_agr[(agregador: offers, outbox, inbox)]
        s_lau[(laudo: price points, reports, outbox, inbox)]
        s_api[(api: watchlist)]
    end

    coletor --- s_col
    agregador --- s_agr
    laudo --- s_lau
    api --- s_api
```

Event arrows go through RabbitMQ, one fanout exchange per event and version (`desconfiometro.{event}.v{version}`). The laudo service publishes `LaudoEmitido` today, but the notificador does not consume it yet. The api reads reports through the laudo service's HTTP endpoint, never from its schema.

## Decisions

- **Two repositories, closed code as a plugin.** The public repo holds the whole system and a reference engine. The production engine, product matching and private sources live in a private repo and load as plugins behind the same interfaces. A mirror script from a private monorepo is the likeliest way to leak a private folder into public history. [ADR 0001](docs/adr/0001-dois-repositorios-e-plugins.md)
- **Pluggable report engine.** Consumers only know `ILaudoEngine`. The reference engine (median and fixed bands) is tested, works, and gives a baseline for the real one. [ADR 0004](docs/adr/0004-motor-plugavel.md)
- **Transactional outbox with Wolverine.** A database write and a broker publish cannot share a transaction. See the next section. [ADR 0003](docs/adr/0003-mensageria-com-outbox.md)
- **Versioned event contracts.** Each event carries `[Evento("name", version)]`, which sets the exchange and queue names. A breaking change becomes a `V2` namespace and a new exchange, and both run side by side until consumers migrate. [ADR 0003](docs/adr/0003-mensageria-com-outbox.md)
- **Source contract with a shared test suite.** Price sources implement `IItemPriceSource` or `IFeedPriceSource`. Every source, public or private, inherits the same contract tests. Expected failures are results, not exceptions. [ADR 0005](docs/adr/0005-contrato-de-fontes.md)
- **Compose now, Kubernetes later.** Few services, one operator, no scale requirement. Production starts as `docker compose` on a VM; k3s with Argo CD is a later step. Services already talk only through events and expose health checks, so the move needs no code change. [ADR 0002](docs/adr/0002-compose-agora-kubernetes-depois.md)

The ADRs are written in Portuguese.

## The hard problem: not losing events

The agregador receives `OfertaColetada`, stores the offer and publishes `PrecoRegistrado`. That is a dual write. If the process dies after the commit and before the publish, the price never reaches the laudo service. If it publishes and the commit fails, the consumer reacts to data that does not exist.

Ruled out:

- **MassTransit v9**: now a commercial product.
- **MassTransit v8**: Apache-2.0, but on a maintenance line. A new project would start on a branch that is winding down.
- **A hand-written outbox on `RabbitMQ.Client`**: dispatch, retries, inbox and reconnection are critical code with no gain for this project.

The solution is Wolverine (MIT). The handler stores the data and returns the event. Wolverine commits the row and an outbox entry in the same EF Core transaction, and a dispatcher publishes from the outbox table. Listeners use a durable inbox. Delivery is at least once, so consumers are idempotent by business key: `OfertaId` is the primary key of the consumer's table, and a duplicate is neither stored nor republished. The envelope id is not used, because a producer retry creates a new one. All of this is configured once, in [`MensageriaExtensions.cs`](src/Desconfiometro.BuildingBlocks/Mensageria/MensageriaExtensions.cs).

The proof is [`OutboxTests.cs`](tests/Desconfiometro.IntegrationTests/OutboxTests.cs), with real Postgres and RabbitMQ in Testcontainers. `Broker_fora_do_ar_deixa_o_evento_na_outbox_e_ele_sai_quando_volta` stops the RabbitMQ container, runs the agregador handler, and asserts one stored offer, one outbox row and nothing delivered. It then restarts the broker and waits for the event to reach the consumer and the outbox to empty. Another test publishes the same offer twice and asserts one write and one publish.

Known debt: Wolverine creates its tables at startup and compiles handlers at runtime with Roslyn. EF migrations and pre-generated handler code (`codegen write` with `TypeLoadMode.Static`) are planned.

Not end to end yet: product matching is not built, so the agregador sends an empty `ItemId` and the laudo service skips those prices with a warning. The price-to-report step has its own integration tests ([`LaudoTests.cs`](tests/Desconfiometro.IntegrationTests/LaudoTests.cs)), including a normal price with an inflated "was" price that comes out as `Falsa`.

## Run it

Requirements: .NET 10 SDK and Docker running.

```bash
dotnet run --project src/Desconfiometro.AppHost
```

Aspire starts Postgres, RabbitMQ and the six services, and opens its dashboard. In Development the coletor uses fake sources, so no network access is needed. Data is not persisted by default; to keep it, set the two passwords described in [`Program.cs`](src/Desconfiometro.AppHost/Program.cs) as user secrets.

Tests:

```bash
dotnet test --solution Desconfiometro.slnx
```

Integration tests start their own Postgres and RabbitMQ with Testcontainers, so Docker must be running.

## What is not here

The production report engine, the tuned product matching, the private price sources and the collected data live in a private repository. They are the product itself; the engineering shown here does not depend on them, and the reference engine runs behind the same interface.

## Status

Running and tested in CI: the coletor with fake sources (a JSON-LD page source exists but is not wired in yet), the agregador, the laudo service with the reference engine, the api watchlist with on-demand reports, and the demo.

In progress: product matching, the notificador, the painel UI, and the first production deploy.

## License

Code under MIT ([LICENSE](LICENSE)). The Desconfiômetro name and brand are not covered.
