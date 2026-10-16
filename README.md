# OrquestradorCompras

Plataforma open source para centralizar compras, pacotes e eventos de entrega em um único painel. O projeto combina API ASP.NET Core, frontend web, workers em Go e PostgreSQL.

## Arquitetura

```text
Gmail / e-mails de compra -> Worker Go -> PostgreSQL <- API ASP.NET Core <- Frontend Web
```

- **API**: ASP.NET Core 10, Entity Framework Core, PostgreSQL e JWT.
- **Web**: HTML, CSS e JavaScript estáticos.
- **Worker**: atualização de rastreio e scraper Gmail com OAuth.
- **Infraestrutura**: Docker Compose e migrations do Entity Framework.

## Funcionalidades atuais

- Cadastro e consulta de pacotes associados a usuários.
- Dashboard com resumo e linha do tempo de eventos.
- Consulta periódica de status por serviço externo.
- Estrutura de autenticação JWT.
- Scraper Gmail com OAuth e escopo de leitura.
- CORS configurável, rate limiting no login e headers HTTP de proteção.
- Containers executados sem privilégios administrativos.

> O projeto ainda é um protótipo em evolução. O login demo permanece desativado por padrão; a autenticação definitiva deve usar OAuth ou credenciais com hash antes de produção.

## Execução rápida

Pré-requisitos: Docker Desktop, Git, .NET SDK 10 e Go 1.25.4.

1. Copie `.env.example` para `.env`.
2. Defina `DB_PASSWORD` e uma `JWT_KEY` aleatória com pelo menos 32 caracteres.
3. Revise `CORS_ALLOWED_ORIGINS`.
4. Execute:

```powershell
docker compose up -d --build
```

A API fica em `http://localhost:5190` e o PostgreSQL é exposto somente em `127.0.0.1:5432`.

```powershell
docker compose ps
docker compose logs -f api
docker compose down
```

## Desenvolvimento

```powershell
dotnet restore Orquestrador.Api/Orquestrador.Api.csproj
dotnet build Orquestrador.Api/Orquestrador.Api.csproj
dotnet run --project Orquestrador.Api
```

```powershell
cd Orquestrador.Worker
go test ./...
go run ./cmd/updater
```

O scraper exige credenciais OAuth locais. Nunca versione `credentials.json`, `token.json`, senhas ou tokens.

## Configuração

| Variável | Finalidade |
|---|---|
| `DB_PASSWORD` | senha local do PostgreSQL |
| `JWT_KEY` | chave de assinatura JWT, mínimo de 32 caracteres |
| `JWT_ISSUER` / `JWT_AUDIENCE` | validação do token |
| `CORS_ALLOWED_ORIGINS` | origens permitidas |
| `ALLOW_DEMO_LOGIN` | deve permanecer `false` fora de testes |
| `LINKTRACK_USER` / `LINKTRACK_TOKEN` | serviço externo de rastreio |
| `ORQUESTRADOR_EMAIL` / `ORQUESTRADOR_PASSWORD` | scraper local |

Veja [SECURITY.md](SECURITY.md) antes de configurar integrações.

## Endpoints principais

- `POST /api/auth/login`
- `GET /api/usuarios`
- `GET /api/pacotes`
- `GET /api/pacotes/status-consultor`
- `POST /api/pacotes`

Os endpoints protegidos exigem `Authorization: Bearer <token>`.

## Qualidade e segurança

O estado atual é validado por build da API, testes Go, validação do Compose, smoke test dos containers e varredura contra segredos conhecidos. O código evita segredos versionados, restringe CORS, protege o frontend contra XSS e roda os containers com usuários sem privilégio.

## Roadmap

- Modelo completo de compras, itens, pedidos e entregas.
- OAuth de e-mail com sincronização incremental.
- Deduplicação idempotente e revisão de extrações incertas.
- Testes de integração e contrato da API.
- Observabilidade, retries e dead-letter queue.
- Exportação e exclusão dos dados do usuário.

## Contribuição

Execute build, testes e Compose antes de abrir uma contribuição. Não inclua dados reais de e-mail, tokens, credenciais ou informações de compras.
