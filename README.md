# OrquestradorCompras

Plataforma open source para centralizar compras, pacotes e eventos de entrega em um único painel. O projeto combina API ASP.NET Core, frontend web, workers em Go e PostgreSQL.

## Arquitetura

```text
Gmail / e-mails de compra -> Worker Go -> PostgreSQL <- API ASP.NET Core <- Frontend Web
```

- **API**: ASP.NET Core 10, Entity Framework Core, PostgreSQL e JWT.
- **Web**: HTML, CSS e JavaScript estáticos.
- **Worker**: atualização de rastreio e scraper Gmail com OAuth; a entrega dos e-mails usa uma chave de integração revogável.
- **Infraestrutura**: Docker Compose e migrations do Entity Framework.

## Funcionalidades atuais

- Cadastro e consulta de pacotes associados a usuários.
- Dashboard com resumo e linha do tempo de eventos.
- Consulta periódica de status por serviço externo.
- Cadastro e login com JWT, senha com PBKDF2-SHA512 e comparação em tempo constante.
- Importação idempotente de e-mails, com classificação de compra, envio e entrega.
- Modelo de compras, itens, pacotes e mensagens de origem.
- Scraper Gmail com OAuth e escopo de leitura.
- CORS configurável, rate limiting no login e headers HTTP de proteção.
- Containers executados sem privilégios administrativos.

> O projeto está em evolução, mas o fluxo principal já é executável localmente. O login demo permanece desativado; para produção, ainda são recomendados observabilidade, revisão de privacidade e testes de integração adicionais.

## Execução rápida

Pré-requisitos: Docker Desktop, Git, .NET SDK 10 e Go 1.25.4.

1. Copie `.env.example` para `.env`.
2. Defina `DB_PASSWORD`, uma `JWT_KEY` aleatória com pelo menos 32 caracteres e uma `EMAIL_INGESTION_KEY` aleatória.
3. Revise `CORS_ALLOWED_ORIGINS`.
4. Defina `EMAIL_INGESTION_USER_ID` com o identificador do usuário que será dono da caixa de e-mail.
5. Execute:

```powershell
docker compose up -d --build
```

A API fica em `http://localhost:5190` e o PostgreSQL é exposto somente em `127.0.0.1:5432`.

O endpoint público `GET /health` confirma que a API está respondendo.
Erros inesperados da API seguem o formato `ProblemDetails`, sem expor stack trace em produção.
Para apontar o frontend para outra API, defina `window.ORQUESTRADOR_API_URL` antes de carregar `app.js`.

```powershell
docker compose ps
docker compose logs -f api
docker compose down
```

## Desenvolvimento

```powershell
dotnet restore Orquestrador.Api/Orquestrador.Api.csproj
dotnet build Orquestrador.Api/Orquestrador.Api.csproj
dotnet test Orquestrador.Api.Tests/Orquestrador.Api.Tests.csproj
dotnet run --project Orquestrador.Api
```

```powershell
cd Orquestrador.Worker
go test ./...
go run ./cmd/updater
```

O scraper exige credenciais OAuth locais. Nunca versione `credentials.json`, `token.json`, senhas ou tokens.
No Compose, o cursor incremental do scraper fica no volume Docker `workerstate`, permitindo consultar apenas mensagens posteriores à última sincronização concluída.

## Configuração

| Variável | Finalidade |
|---|---|
| `DB_PASSWORD` | senha local do PostgreSQL |
| `JWT_KEY` | chave de assinatura JWT, mínimo de 32 caracteres |
| `JWT_ISSUER` / `JWT_AUDIENCE` | validação do token |
| `CORS_ALLOWED_ORIGINS` | origens permitidas |
| `EMAIL_INGESTION_KEY` | chave revogável usada pelo scraper para enviar e-mails à API |
| `EMAIL_INGESTION_USER_ID` | usuário dono da caixa de e-mail importada |
| `LINKTRACK_USER` / `LINKTRACK_TOKEN` | serviço externo de rastreio |
| `ORQUESTRADOR_API_URL` | URL da API usada pelo scraper |
| `ORQUESTRADOR_SYNC_STATE_PATH` | arquivo persistido com o cursor da última sincronização do Gmail |

Veja [SECURITY.md](SECURITY.md) antes de configurar integrações.

## Endpoints principais

- `POST /api/auth/login`
- `POST /api/auth/register`
- `GET /api/usuarios`
- `DELETE /api/usuarios/me`
- `GET /api/usuarios/me/export`
- `GET /api/compras`
- `GET /api/compras/{id}`
- `POST /api/compras`
- `POST /api/importacao/email`
- `GET /health`
- `GET /api/pacotes`
- `GET /api/pacotes/status-consultor`
- `POST /api/pacotes`

Os endpoints protegidos exigem `Authorization: Bearer <token>`.

## Qualidade e segurança

O estado atual é validado por build sem avisos da API, testes xUnit de senha, testes Go do parser, validação do Compose, migrações aplicadas no PostgreSQL e smoke test dos containers. O código evita segredos versionados, restringe CORS, aplica rate limit e headers de segurança, protege o frontend contra XSS e roda os containers com usuários sem privilégio.

## Roadmap

- Testes de integração e contrato da API.
- Sincronização incremental com cursor/etiqueta do provedor de e-mail.
- Revisão de extrações incertas e tela de confirmação do usuário.
- Testes de integração e contrato da API.
- Observabilidade, retries e dead-letter queue.
- Exportação e exclusão dos dados do usuário.

## Contribuição

Execute build, testes e Compose antes de abrir uma contribuição. Não inclua dados reais de e-mail, tokens, credenciais ou informações de compras.
