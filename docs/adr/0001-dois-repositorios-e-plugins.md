# 0001. Dois repositórios e motor como plugin

Status: aceito

## Contexto

O projeto é portfólio e produto. O portfólio precisa mostrar a engenharia inteira em código aberto. O produto depende de afinação do motor, do casamento de produto, de fontes privadas e de dados, e isso não pode estar num repositório público.

## Decisão

- Repositório público `desconfiometro`, licença MIT, começado do zero: solução completa, interfaces e implementações de referência.
- Repositório privado `desconfiometro-motor`, sem licença (todos os direitos reservados): motor real, casamento afinado, fontes privadas e configuração de produção.
- O código fechado entra como plugin, carregado por `AssemblyLoadContext` e registrado por injeção de dependência no deploy.
- A imagem de produção parte da imagem pública (`FROM`), acrescenta os plugins e vai para um registry privado.
- O motor real nunca vai para o Blazor WASM da demo, que roda só o motor de referência com dados sintéticos.

Alternativas descartadas:

- **Monorepo privado com espelho público.** Para quem trabalha sozinho, o script de espelho é o caminho mais provável de um diretório privado parar no histórico público.
- **Licença BSL ou source-available no motor.** Qualquer licença que publique o código entrega as heurísticas. Licença protege contra uso, não contra cópia da ideia. Fechado é o que protege.

## Consequências

- Dois repositórios sem espelho: a fronteira é de pacote, e vazar por acidente fica difícil.
- .NET se descompila fácil, então a imagem de produção nunca vai para registry público.
- A interface entre os dois lados vira contrato estável e precisa de teste de contrato.
- Dois CIs para manter.
