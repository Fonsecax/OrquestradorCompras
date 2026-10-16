# Contribuindo

Obrigado por contribuir com o OrquestradorCompras.

## Ambiente local

1. Copie `.env.example` para `.env` e gere valores locais para as chaves.
2. Suba a infraestrutura com `docker compose up -d --build`.
3. Rode `dotnet test Orquestrador.Api.Tests/Orquestrador.Api.Tests.csproj`.
4. Rode `go test ./...` dentro de `Orquestrador.Worker`.

## Pull requests

- Explique o problema e a decisão técnica.
- Inclua ou atualize testes para mudanças de comportamento.
- Não inclua tokens, credenciais, e-mails reais ou dados de compras.
- Mantenha mudanças pequenas e compatíveis com a arquitetura modular atual.
