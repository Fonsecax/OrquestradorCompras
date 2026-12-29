# OrquestradorCompras

[![CI](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml/badge.svg)](https://github.com/Fonsecax/OrquestradorCompras/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Go](https://img.shields.io/badge/Go-1.25-00ADD8?logo=go&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-15-4169E1?logo=postgresql&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

**Português (Brasil)** · [English](README.en.md)

Plataforma open source (licença MIT) para centralizar compras, pacotes e eventos de entrega em um único painel. O projeto combina API em ASP.NET Core, frontend web estático, scraper de e-mails em Go e PostgreSQL.

## Arquitetura

```text
Gmail (OAuth 2.0, somente leitura)
        │
        ▼
scraper (Go) ──POST /api/importacao/email──▶ API ASP.NET Core ──▶ PostgreSQL
        │            + status da sincronização        ▲      │
        └─────────────────────────────────────────────┘      └──▶ LinkTrack (rastreio)
                                                               ▲
                                             Frontend Web ─────┘ (nginx / mesmo domínio)
```

- **API**: ASP.NET Core 10, Entity Framework Core, PostgreSQL, JWT e background service que consulta o LinkTrack para atualizar o status dos pacotes.
- **Web**: HTML, CSS e JavaScript estáticos (sem build step), com login/cadastro, sessão restaurada após recarregar, dashboard, filtros, detalhes de compra, privacidade de dados e status da leitura do Gmail. Em produção é servido por nginx, que também faz proxy de `/api` e `/health` para a API (mesma origem, sem CORS).
- **Worker (`cmd/scraper`)**: autentica no Gmail via OAuth 2.0 somente leitura (`scraper auth`), lê e-mails de forma incremental, extrai códigos de rastreio do assunto/corpo, envia eventos à API com chave de integração revogável e registra o resultado da sincronização.
- **Worker (`main.go` / `cmd/updater`)**: simulador de progresso de rastreio para demonstração local; **não** deve ser usado em produção.
- **Infraestrutura**: Docker Compose (db, api, web), Dockerfiles multi-stage, migrations do Entity Framework e override de deploy para Traefik na VPS.

## Autenticação em duas camadas

É importante separar os dois logins do sistema:

1. **Login do painel (e-mail + senha)**: cria a conta do usuário, gera o JWT e protege compras, pacotes e dados pessoais. Senha armazenada com PBKDF2-SHA512 e comparação em tempo constante; o frontend guarda o token apenas em `sessionStorage` e o valida em `GET /api/auth/me` ao recarregar.
2. **Autenticação do Gmail (OAuth 2.0)**: autoriza o scraper a ler e-mails com escopo `gmail.readonly`. É independente do login do painel e acontece uma vez via `scraper auth` (ou `go run ./cmd/scraper auth`), salvando `token.json` fora do Git. O scraper envia os e-mails à API usando a chave `EMAIL_INGESTION_KEY` e o usuário dono da caixa definido em `EMAIL_INGESTION_USER_ID`.

Sem o token OAuth do Gmail o scraper não lê e-mails; sem o login do painel o usuário não vê os dados. A interface mostra o status da última leitura do Gmail para deixar isso visível.

## Funcionalidades atuais

- Cadastro e login com JWT, validação clara de erros, logout, restauração de sessão e rate limiting por IP no login.
- Dashboard com resumo, linha do tempo de pacotes, busca e filtro por status.
- Lista de compras com busca e detalhe sob demanda (itens e pacotes vinculados).
- Cadastro manual de pacote e de compra pela interface.
- Exportação e exclusão dos dados do usuário (LGPD), incluindo o status de sincronização.
- Importação idempotente de e-mails, com classificação de compra, envio e entrega.
- Scraper Gmail com OAuth somente leitura, comando dedicado de autenticação, renovação de token persistida, paginação, leitura do corpo do e-mail, cursor incremental e relatório de sincronização.
- Consulta de status por serviço externo (LinkTrack) em background.
- CORS configurável, headers HTTP de proteção, `ProblemDetails` para erros e containers executados sem privilégios administrativos.

> O fluxo principal é executável localmente. Para produção, ainda são recomendados observabilidade, revisão de privacidade e testes de integração adicionais; veja o [Roadmap](#roadmap).

## Execução rápida

Pré-requisitos: Docker + Docker Compose, Git, .NET SDK 10 e Go 1.25.4 (para desenvolvimento/testes locais fora do Docker).

1. Copie `.env.example` para `.env`.
2. Defina `DB_PASSWORD`, uma `JWT_KEY` aleatória com pelo menos 32 caracteres e uma `EMAIL_INGESTION_KEY` aleatória.
3. Revise `CORS_ALLOWED_ORIGINS` (para uso via nginx na mesma origem, use `http://localhost:8080`).
4. Defina `EMAIL_INGESTION_USER_ID` com o identificador do usuário que será dono da caixa de e-mail (veja abaixo).
5. Suba a infraestrutura:

```bash
docker compose up -d --build
```

O frontend fica em `http://localhost:8080` (nginx faz proxy de `/api` e `/health` para a API) e a API fica em `http://localhost:5190`. O PostgreSQL é exposto somente em `127.0.0.1:5432`.

Para obter o `EMAIL_INGESTION_USER_ID`: crie a conta pelo frontend e consulte `GET /api/usuarios` com o token retornado pelo login, ou consulte a tabela `"Usuarios"` no PostgreSQL. Depois de alterar `.env`, rode `docker compose up -d` para recriar a API.

Se preferir servir o frontend sem Docker:

```bash
python3 -m http.server 8080 -d Orquestrador.Web
```

Nesse caso o frontend em `localhost` usa `http://localhost:5190` como API por padrão. Para apontar para outra API, edite `Orquestrador.Web/config.js` ou defina `window.ORQUESTRADOR_API_URL` antes de carregar `app.js`.

Comandos úteis:

```bash
docker compose ps
docker compose logs -f api
docker compose logs -f web
docker compose down
```

Para incluir o simulador de rastreio no ambiente local:

```bash
docker compose --profile demo up -d --build
```

## Desenvolvimento

```bash
dotnet restore Orquestrador.slnx
dotnet build Orquestrador.Api/Orquestrador.Api.csproj --no-restore --configuration Release
dotnet test Orquestrador.Api.Tests/Orquestrador.Api.Tests.csproj --no-restore --configuration Release
dotnet run --project Orquestrador.Api
```

```bash
cd Orquestrador.Worker
go test ./...
go vet ./...
go run ./cmd/updater   # simulador de rastreio
go run ./cmd/scraper auth   # autoriza o Gmail uma vez e salva o token
go run ./cmd/scraper        # sincroniza e-mails (equivale a `scraper sync`)
```

O scraper exige credenciais OAuth locais (`Orquestrador.Worker/cmd/scraper/credentials.json` e `token.json`, configuráveis por `ORQUESTRADOR_GMAIL_CREDENTIALS_PATH` e `ORQUESTRADOR_GMAIL_TOKEN_PATH`). Nunca versione `credentials.json`, `token.json`, senhas ou tokens. Em produção, use caminhos absolutos fora do repositório e permissão `600`.

O cursor incremental fica em `ORQUESTRADOR_SYNC_STATE_PATH` (no Compose, volume `workerstate` em `/app/state/sync_state.json`). Ele guarda a última sincronização concluída e o `internalDate` da última mensagem tratada, permitindo sobrepor o dia na consulta do Gmail sem reprocessar mensagens antigas nem pular mensagens do mesmo dia.

## Configuração

| Variável | Finalidade |
|---|---|
| `DB_PASSWORD` | senha local do PostgreSQL |
| `JWT_KEY` | chave de assinatura JWT, mínimo de 32 caracteres |
| `JWT_ISSUER` / `JWT_AUDIENCE` | validação do token |
| `CORS_ALLOWED_ORIGINS` | origens permitidas (separadas por vírgula) |
| `EMAIL_INGESTION_KEY` | chave revogável usada pelo scraper para enviar e-mails e status à API |
| `EMAIL_INGESTION_USER_ID` | usuário dono da caixa de e-mail importada |
| `ORQUESTRADOR_API_URL` | URL da API usada pelo scraper (no deploy atual, `https://compras.fonsecax.dev`) |
| `ORQUESTRADOR_INTEGRATION_KEY` | chave de integração usada pelo scraper (deve ser igual a `EMAIL_INGESTION_KEY`) |
| `ORQUESTRADOR_SYNC_STATE_PATH` | arquivo persistido com o cursor da última sincronização do Gmail |
| `ORQUESTRADOR_GMAIL_CREDENTIALS_PATH` | JSON de credenciais OAuth Desktop do Google Cloud |
| `ORQUESTRADOR_GMAIL_TOKEN_PATH` | arquivo do token OAuth gerado por `scraper auth` |
| `ORQUESTRADOR_GMAIL_REQUEST_DELAY_MS` | pausa entre leituras de mensagens para respeitar a cota do Gmail (padrão `300` ms; há retry automático em 403/429 de cota) |
| `COMPRAS_DOMAIN` | domínio público do frontend no override de VPS (padrão `compras.fonsecax.dev`) |
| `DATABASE_URL` | conexão PostgreSQL usada pelo worker simulador |
| `LINKTRACK_USER` / `LINKTRACK_TOKEN` | serviço externo de rastreio |

Veja [SECURITY.md](SECURITY.md) antes de configurar integrações.

## Endpoints principais

- `POST /api/auth/register`
- `POST /api/auth/login`
- `GET /api/auth/me` (autenticado)
- `GET /api/usuarios` (autenticado)
- `DELETE /api/usuarios/me`
- `GET /api/usuarios/me/export`
- `GET /api/compras`
- `GET /api/compras/{id}`
- `POST /api/compras`
- `POST /api/importacao/email` (chave de integração ou JWT)
- `POST /api/importacao/sync-status` (chave de integração ou JWT)
- `GET /api/importacao/status` (autenticado)
- `GET /api/pacotes`
- `POST /api/pacotes`
- `GET /api/pacotes/status-consultor`
- `GET /health`

Os endpoints protegidos exigem `Authorization: Bearer <token>`.

## Qualidade e segurança

O CI valida build sem avisos e testes xUnit da API, além de `go test` e `go vet` do worker. O projeto evita segredos versionados, restringe CORS, aplica rate limit por IP no login, usa headers de segurança e CSP no frontend, escapa todo conteúdo vindo da API via `textContent` (sem `innerHTML`) e roda os containers com usuários sem privilégio.

## Roadmap

- Conectar/revogar Gmail diretamente pela interface web (hoje o fluxo é `scraper auth` + token no servidor).
- Importar também e-mails de pedido/pagamento sem código de rastreio, agrupando-os por número de pedido.
- Testes de integração e contrato da API com PostgreSQL real.
- Tela de revisão para extrações incertas.
- Observabilidade, retries e dead-letter queue para o pipeline de e-mails.
- Substituir o worker simulador por um worker real de atualização de rastreio.
- Release 1.0 com demo hospedada e dados sintéticos.

## Deploy

O passo a passo para VPS com Traefik, HTTPS via Cloudflare DNS-01, OAuth do Gmail e backup está em [docs/DEPLOY_VPS.md](docs/DEPLOY_VPS.md).

## Contribuição

Execute build, testes e Compose antes de abrir uma contribuição. Não inclua dados reais de e-mail, tokens, credenciais ou informações de compras. Veja [CONTRIBUTING.md](CONTRIBUTING.md) e [SECURITY.md](SECURITY.md).
