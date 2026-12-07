# Desconfiômetro

[![CI](https://github.com/Rafael-CN/desconfiometro/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Rafael-CN/desconfiometro/actions/workflows/ci.yml)

Diz se a promoção é real.

Tu cadastra o produto que quer. O Desconfiômetro acompanha o preço e só avisa quando ele está de fato abaixo do normal, com um laudo: preço justo, desvio, veredito e o motivo em uma linha.

> Em construção. Ainda não há versão publicada.

## O problema

Promoção falsa é comum. Segundo o Procon-SP, só 4,48% dos consumidores veem desconto real. Em levantamento do Procon Vitória (2025), 7 de cada 10 itens estavam mais caros na semana da Black Friday.

Sites de histórico mostram a curva, mas não julgam. Grupos de ofertas alertam tudo, sem filtro. O Desconfiômetro faz o julgamento: compara o preço de agora com o histórico do produto e diz se o desconto existe.

## Exemplo de laudo

Dado fictício, só para ilustrar o formato.

```text
Produto:   Fone sem fio XYZ (exemplo)
Preço:     R$ 199,00
Preço justo (faixa): R$ 240 a R$ 265
Desvio:    abaixo da mediana do histórico
Veredito:  boa
Motivo:    abaixo da faixa normal e sem alta recente antes do desconto.
```

Vereditos possíveis: boa, joia, forte, suspeito, falsa e "sem laudo ainda" (quando o histórico é curto demais para julgar).

## Arquitetura

Serviços pequenos, cortados onde a fronteira entre aberto e fechado muda. Falam entre si só por evento, via RabbitMQ.

```mermaid
flowchart LR
    F[Fontes públicas de ofertas] --> C[coletor]
    C -->|OfertaColetada| MQ{{RabbitMQ}}
    MQ --> A[agregador]
    A -->|PrecoRegistrado| MQ
    MQ --> L[laudo]
    L -->|LaudoEmitido| MQ
    MQ --> N[notificador]
    N -->|AlertaEnviado| MQ
    N --> T[Telegram]
    API[api] -->|item cadastrado| MQ
    API -->|laudo sob demanda| L
    P[painel Blazor] --> API
    A --- DB[(PostgreSQL + pgvector)]
    L --- DB
    N --- DB
    API --- DB
```

Cada serviço grava no próprio schema do Postgres. Quem grava e publica usa outbox transacional. Decisões em [`docs/adr/`](docs/adr/).

## Stack

- .NET 10 e C# 14
- .NET Aspire para subir tudo local
- PostgreSQL com pgvector
- RabbitMQ
- OpenTelemetry
- Blazor no painel

## Como rodar

Pré-requisitos: SDK do .NET 10 e Docker de pé.

```bash
dotnet run --project src/Desconfiometro.AppHost
```

O Aspire sobe o Postgres, o RabbitMQ e os serviços, e abre o painel de observabilidade local.

#### Dados locais

Sem configurar nada, o AppHost sobe Postgres e RabbitMQ sem volume e com senha sorteada pelo Aspire: os dados somem ao derrubar.

Para os dados sobreviverem a derrubar e subir, defina uma vez as senhas com os user-secrets do AppHost (valores à tua escolha); com elas, Postgres e RabbitMQ usam volume persistente. Se trocar a senha depois, apague os volumes antigos (`docker volume ls`, procure os do `postgres` e do `rabbitmq`).

```bash
dotnet user-secrets set Parameters:postgres-password "<senha>" --project src/Desconfiometro.AppHost
dotnet user-secrets set Parameters:rabbitmq-password "<senha>" --project src/Desconfiometro.AppHost
```

### Demo no navegador

A demo (`src/Desconfiometro.Demo`) é um Blazor WebAssembly que roda o motor de referência sobre séries sintéticas, sem servidor. Também aceita a tua própria lista de preços.

```bash
dotnet run --project src/Desconfiometro.Demo
```

Para publicar como site estático, `dotnet publish src/Desconfiometro.Demo -c Release` e sirva a pasta `wwwroot` da saída. Ver [ADR 0006](docs/adr/0006-demo-estatica.md).

## O que não está aqui

Este repositório tem a engenharia inteira, com um motor de referência que funciona. Fica de fora, num repositório privado:

- o motor de produção do laudo;
- o casamento de produto afinado;
- as fontes privadas de ofertas;
- os dados e a configuração de produção.

Isso é o que faz o produto real funcionar. Mostro em entrevista.

O motor de referência (mediana e faixas fixas) roda atrás da mesma interface, `ILaudoEngine`. Quem clona o repo recebe um sistema completo e honesto, mas não o laudo de produção. Ver [ADR 0001](docs/adr/0001-dois-repositorios-e-plugins.md) e [ADR 0004](docs/adr/0004-motor-plugavel.md).

## Roadmap

1. **Base local:** solução .NET, domínio testado, persistência, Aspire.
2. **Coleta oficial:** fonte pública de ofertas e teste de contrato para todo coletor.
3. **Laudo e alerta:** motor de referência, bot, outbox e consumidor idempotente.
4. **Painel e demo:** painel Blazor e demo pública com dados sintéticos.
5. **Produção:** deploy em VM com Compose; Kubernetes depois.

## Licença

O código é MIT (ver [LICENSE](LICENSE)). O nome Desconfiômetro e a marca não estão cobertos pela licença.
