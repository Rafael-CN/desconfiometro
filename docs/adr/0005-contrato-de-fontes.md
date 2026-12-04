# 0005. Contrato de fontes de preço

Status: aceito

## Contexto

O Coletor lê preços de várias fontes. As públicas ficam neste repositório; as privadas ficam no repositório fechado e entram como plugin (ADR 0001), implementando a mesma interface. Existem dois jeitos de uma fonte funcionar no produto: consulta por item cadastrado (a API oficial de uma loja, a página que o usuário cadastrou) e feed contínuo de ofertas, que não sabe de itens. O contrato precisa ser estável, sem nada específico de uma fonte, e verificável por teste.

## Decisão

- Projeto `Desconfiometro.Coleta.Abstractions`, sem dependência de pacote. É a única referência dos plugins.
- `IPriceSource` só tem `Id` (estável, minúsculo, sem espaços). A capacidade vem de duas interfaces que o estendem:
  - `IItemPriceSource.ColetarAsync(ItemMonitorado, CancellationToken)` devolve `ResultadoColeta`;
  - `IFeedPriceSource.OfertasAsync(CancellationToken)` devolve `IAsyncEnumerable<OfertaBruta>`.
  Uma fonte implementa uma ou as duas. O Coletor registra tudo como `IPriceSource` e descobre a capacidade pelo tipo.
- Tipos: `ItemMonitorado` (id, nome, url, EAN e SKU opcionais) e `OfertaBruta` (loja, URL, título, preço, moeda, preço "de" opcional, EAN e SKU opcionais, momento da coleta).
- Erros esperados são três: `FonteIndisponivel`, `ItemIndisponivel` e `Bloqueada`.
  - Fonte por item: vão em `ResultadoColeta.Falha`, sem exceção, porque o Coletor reage a cada um de um jeito (pular item, esperar, parar de insistir).
  - Feed: um fluxo não devolve resultado no meio, então vira `FonteException` com a mesma `FalhaDaFonte`.
  - Qualquer outra exceção que escape de uma fonte é bug dela. O Coletor isola e registra, sem derrubar as outras fontes.
- O cancelamento sempre lança `OperationCanceledException`.
- Teste de contrato no projeto `Desconfiometro.Coleta.Contrato`: `ContratoDeFonteDeItem` e `ContratoDeFonteDeFeed` são classes abstratas que toda fonte herda, públicas ou plugins privados. As regras ficam em `VerificadorDeContrato`, chamável direto, e é assim que os testes mostram uma fonte quebrada falhando. Regras: preço positivo, moeda preenchida, URL absoluta https, momento da coleta preenchido, loja e título preenchidos, cancelamento respeitado, falha esperada nunca vira exceção genérica, `Id` estável.
- `FonteFake` (por item) e `FonteFakeFeed` (feed) passam na suite e servem a teste e demo. O Coletor só as registra em Development.

Alternativas descartadas:

- **Uma interface só, com os dois métodos.** Obriga cada fonte a implementar o que não faz, ou a lançar `NotSupportedException`.
- **Uma interface só, com capacidade declarada (`Capacidades` ou `Modo`).** Move para execução o erro que o compilador pegaria, e o Coletor teria de confiar na declaração.
- **Só exceções para os erros.** Falha de fonte é rotina (anúncio que sumiu); tratar como exceção obscurece o fluxo e custa mais.
- **Só `IAsyncEnumerable<OfertaBruta>` para tudo.** Perde o item consultado e o resultado tipado por item.

## Consequências

- Fonte nova, aberta ou fechada, entra do mesmo jeito: implementa uma interface, herda a suite, registra no DI.
- Mudar o contrato exige coordenar os dois repositórios; por isso ele é pequeno e sem dependências.
- O evento `OfertaColetada` v1 ainda não leva EAN, SKU nem preço "de". O Coletor os descarta por enquanto.
- O Coletor referencia o projeto das fakes, mas só as registra em Development.