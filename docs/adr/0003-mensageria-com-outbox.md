# 0003. Mensageria com outbox

Status: proposto

## Contexto

Os serviços se comunicam por eventos no RabbitMQ. Quem grava no banco e publica evento não pode perder a mensagem nem publicar algo que não foi gravado. A entrega é pelo menos uma vez, então o consumidor vê duplicata.

## Decisão

Eventos do fluxo principal:

1. `OfertaColetada`
2. `PrecoRegistrado`
3. `LaudoEmitido`
4. `AlertaEnviado`

- **Outbox transacional:** o serviço grava o dado e o evento na mesma transação (EF Core). Um despachante publica a partir da tabela de outbox.
- **Consumidor idempotente:** cada mensagem tem um id; o consumidor registra o que já processou e ignora repetição. Isso vale principalmente para o envio de alerta.
- **Biblioteca em aberto:** MassTransit v8 (Apache; a v9 passou a ter licença comercial) ou Wolverine. O cliente puro do RabbitMQ também é opção. A escolha fica para um spike e vira atualização deste ADR.

## Consequências

- Nenhum evento perdido e nenhum evento fantasma.
- Complexidade extra: tabela de outbox, despachante e tabela de mensagens processadas.
- A biblioteca escolhida muda a forma de configurar, não o desenho.
- Conferir a licença da versão fixada antes de adotar.
