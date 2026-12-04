# 0002. Compose agora, Kubernetes depois

Status: aceito

## Contexto

Há poucos serviços, um operador só e nenhuma exigência de escala. Kubernetes não se justifica por carga. Ele se justifica por GitOps e por aprendizado, e custa tempo de operação.

## Decisão

- v0.1: `docker compose` numa VM. Local, o Aspire sobe tudo.
- Épico futuro: k3s numa VM com Argo CD, para deploy declarativo a partir de um repo de deploy privado.
- Manifests de exemplo (Kustomize) podem ficar no repo público. Valores de produção e segredos não.

## Consequências

- Sobe rápido e sem custo de operação de cluster.
- Deploy por ssh, sem GitOps, até o épico do Kubernetes.
- O Kubernetes traria: deploy declarativo com Argo CD, rollback por git, reconciliação contínua, acesso privado ao painel e à observabilidade pelo operator do Tailscale, e várias réplicas por serviço.
- Os serviços já falam só por evento e têm health check, então a migração não exige mudar código.
