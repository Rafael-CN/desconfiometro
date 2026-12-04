# 0004. Motor de laudo plugável

Status: aceito

## Contexto

O laudo é o produto. A afinação que o torna bom não pode ficar em repositório público, mas o repo público precisa funcionar de ponta a ponta e ser testável.

## Decisão

- O domínio define a interface `ILaudoEngine`: recebe a série de preços e o preço atual, devolve o laudo (preço justo, desvio, veredito e motivo).
- **Motor de referência (público):** mediana simples e faixas fixas, com testes unitários e de propriedade. Funciona, é honesto, e não é o de produção.
- **Motor real (privado):** implementa a mesma interface, entra como plugin no deploy (ver ADR 0001).
- Quem consome o motor só conhece a interface. Um teste de contrato vale para os dois.

## Consequências

- O repo público roda sozinho, com dados sintéticos.
- O motor real pode mudar sem tocar no código aberto.
- Mudar a interface exige coordenar os dois repositórios.
- O motor de referência dá um piso de qualidade para comparar o real.
