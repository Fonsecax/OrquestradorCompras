# OrquestradorCompras

[![CI](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml/badge.svg)](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.25-00ADD8?logo=go&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-15-4169E1?logo=postgresql&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

Plataforma open source (licença MIT) para centralizar compras, pacotes e eventos de entrega em um único painel. O projeto combina API em ASP.NET Core, frontend web estático, scraper de e-mails em Go e PostgreSQL.

## Arquitetura

```text
Gmail (OAuth, somente leitura)
        │
        ▼
scraper (Go) ──POST /api/importacao/email──▶ API ASP.NET Core ──▶ PostgreSQL
                                                   ▲      │
                              Frontend Web ────────┘      └──▶ LinkTrack (rastreio)
```

- **API**: ASP.NET Core 10, Entity Framework Core, PostgreSQL, JWT e background service que consulta o LinkTrack para atualizar o status dos pacotes.
- **Web**: HTML, CSS e JavaScript estáticos (sem build step), com login/cadastro, dashboard, compras e privacidade de dados.
- **Worker (`cmd/scraper`)**: lê o Gmail de forma incremental com OAuth somente leitura, classifica e extrai códigos de rastreio e envia os eventos para a API usando uma chave de integração revogável.
- **Worker (`main.go` / `cmd/updater`)**: simulador de progresso de rastreio para demonstração local; **não** deve ser usado em produção.
- **Infraestrutura**: Docker Compose, Dockerfiles multi-stage e migrations do Entity Framework.

## Funcionalidades atuais

- Cadastro e login com JWT, senha com PBKDF2-SHA512 e comparação em tempo constante.
- Cadastro e listagem de pacotes e compras associados ao usuário autenticado.
- Dashboard com resumo e linha do tempo de eventos.
- Consulta de status por serviço externo (LinkTrack) em background.
- Importação idempotente de e-mails, com classificação de compra, envio e entrega.
- Modelo de compras, itens, pacotes e mensagens de origem.
- Scraper Gmail com OAuth e cursor de sincronização persistido.
- Exportação e exclusão dos dados do usuário (LGPD).
- CORS configurável, rate limiting no login, headers HTTP de proteção e `ProblemDetails` para erros.
- Containers executados sem privilégios administrativos.

> O projeto está em evolução, mas o fluxo principal já é executável localmente. O login demo permanece desativado por padrão; para produção, ainda são recomendados observabilidade, revisão de privacidade e testes de integração adicionais.

## Execução rápida

Pré-requisitos: Docker + Docker Compose, Git, .NET SDK 10 e Go 1.25.4.

1. Copie `.env.example` para `.env`.
2. Defina `DB_PASSWORD`, uma `JWT_KEY` aleatória com pelo menos 32 caracteres e uma `EMAIL_INGESTION_KEY` aleatória.
3. Revise `CORS_ALLOWED_ORIGINS`.
4. Defina `EMAIL_INGESTION_USER_ID` com o identificador do usuário que será dono da caixa de e-mail.
5. Suba a infraestrutura:

```bash
docker compose up -d --build
```

A API fica em `http://localhost:5190` e o PostgreSQL é exposto somente em `127.0.0.1:5432`.
O endpoint público `GET /health` confirma que a API está respondendo.
Erros inesperados da API seguem o formato `ProblemDetails`, sem expor stack trace em produção.

6. Sirva o frontend estático:

```bash
python3 -m http.server 8080 -d Orquestrador.Web
```

Acesse `http://localhost:8080`. Para apontar o frontend para outra API, defina `window.ORQUESTRADOR_API_URL` antes de carregar `app.js` (por exemplo, um `<script>` inline no `index.html` antes de `<script src="app.js"></script>`).

Comandos úteis:

```bash
docker compose ps
docker compose logs -f api
docker compose down
```

Para incluir o simulador de rastreio no ambiente local:

```bash
docker compose --profile demo up -d --build
```

## Desenvolvimento

```bash
dotnet restore Orquestrador.slnx
dotnet build Orquestrador.Api/Orquestrador.Api.csproj --configuration Release
dotnet test Orquestrador.Api.Tests/Orquestrador.Api.Tests.csproj --configuration Release
dotnet run --project Orquestrador.Api
```

```bash
cd Orquestrador.Worker
go test ./...
go vet ./...
go run ./cmd/updater   # simulador de rastreio
go run ./cmd/scraper   # importação Gmail (exige credenciais OAuth locais)
```

O scraper exige credenciais OAuth locais (`Orquestrador.Worker/cmd/scraper/credentials.json` e `token.json`). Nunca versione `credentials.json`, `token.json`, senhas ou tokens.
No Compose, o volume Docker `workerstate` é montado em `/app/state` e reservado para persistir o cursor incremental do scraper (`ORQUESTRADOR_SYNC_STATE_PATH`), permitindo consultar apenas mensagens posteriores à última sincronização concluída.

## Configuração

| Variável | Finalidade |
|---|---|
| `DB_PASSWORD` | senha local do PostgreSQL |
| `JWT_KEY` | chave de assinatura JWT, mínimo de 32 caracteres |
| `JWT_ISSUER` / `JWT_AUDIENCE` | validação do token |
| `CORS_ALLOWED_ORIGINS` | origens permitidas (separadas por vírgula) |
| `EMAIL_INGESTION_KEY` | chave revogável usada pelo scraper para enviar e-mails à API |
| `EMAIL_INGESTION_USER_ID` | usuário dono da caixa de e-mail importada |
| `ORQUESTRADOR_API_URL` | URL da API usada pelo scraper |
| `ORQUESTRADOR_INTEGRATION_KEY` | chave de integração usada pelo scraper local (deve ser igual a `EMAIL_INGESTION_KEY`) |
| `ORQUESTRADOR_SYNC_STATE_PATH` | arquivo persistido com o cursor da última sincronização do Gmail |
| `DATABASE_URL` | conexão PostgreSQL usada pelo worker simulador |
| `LINKTRACK_USER` / `LINKTRACK_TOKEN` | serviço externo de rastreio |
| `ALLOW_DEMO_LOGIN` | habilita login demo (padrão `false`) |

Veja [SECURITY.md](SECURITY.md) antes de configurar integrações.

## Endpoints principais

- `POST /api/auth/login`
- `POST /api/auth/register`
- `GET /api/usuarios` (autenticado)
- `DELETE /api/usuarios/me`
- `GET /api/usuarios/me/export`
- `GET /api/compras`
- `GET /api/compras/{id}`
- `POST /api/compras`
- `POST /api/importacao/email` (chave de integração)
- `GET /health`
- `GET /api/pacotes`
- `GET /api/pacotes/status-consultor`
- `POST /api/pacotes`

Os endpoints protegidos exigem `Authorization: Bearer <token>`.

## Qualidade e segurança

O CI valida build sem avisos e testes xUnit da API, além de `go test` e `go vet` do worker. Localmente, o projeto é validado com testes dos fluxos de autenticação e ingestão, Compose, migrations aplicadas no PostgreSQL e smoke test dos containers. O código evita segredos versionados, restringe CORS, aplica rate limit e headers de segurança, protege o frontend contra XSS e roda os containers com usuários sem privilégio.

## Roadmap

- Testes de integração e contrato da API com PostgreSQL real.
- Concluir revisão de extrações incertas e tela de confirmação do usuário.
- Observabilidade, retries e dead-letter queue para o pipeline de e-mails.
- Substituir o worker simulador por um worker real de atualização de rastreio.
- Conectar/revogar Gmail diretamente pela interface web.
- Release 1.0 com demo hospedada e dados sintéticos.

## Deploy

O passo a passo para VPS, HTTPS com Caddy, OAuth do Gmail e backup está em [docs/DEPLOY_VPS.md](docs/DEPLOY_VPS.md).

## Contribuição

Execute build, testes e Compose antes de abrir uma contribuição. Não inclua dados reais de e-mail, tokens, credenciais ou informações de compras. Veja [CONTRIBUTING.md](CONTRIBUTING.md) e [SECURITY.md](SECURITY.md).
