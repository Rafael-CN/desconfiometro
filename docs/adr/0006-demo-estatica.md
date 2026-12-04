# 0006. Demo pública como site estático

Status: aceito

## Contexto

O projeto precisa de algo no ar que qualquer pessoa abra e entenda em segundos, antes da VM de produção (ADR 0002). Os serviços dependem de Postgres e RabbitMQ e não cabem num host gratuito. O motor de produção não pode ir para o navegador: uma DLL baixada é código entregue (ADR 0001).

## Decisão

- Projeto `Desconfiometro.Demo`, Blazor WebAssembly standalone. Referencia só `Domain`, `Laudo.Referencia` e `Sinteticos`. Nada de banco, fila, fonte de preço ou `ServiceDefaults`.
- O `ILaudoEngine` registrado é sempre o `MotorDeReferencia`. A demo mostra os cenários do gerador de séries sintéticas e aceita uma lista de preços digitada pela pessoa; nada é coletado.
- A saída de `dotnet publish` é um site estático (`wwwroot`), publicado num host de arquivos estáticos (Vercel). O build roda com o SDK do .NET, não no host: o host só recebe os arquivos prontos.
- A lógica fora do markup (leitura de preço, formatação e geometria do gráfico) fica em classes testadas em `Desconfiometro.Demo.Tests`.

## Consequências

- A demo funciona sem servidor e sem custo, e não expõe nada do produto fechado.
- O primeiro carregamento baixa o runtime do .NET (alguns MB comprimidos).
- Deploy contínuo pelo CI exige um token do host guardado como segredo do repositório; enquanto ele não existe, o deploy é feito à mão com a CLI.
