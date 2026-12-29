# Deploy em VPS (guia operacional)

Guia para colocar o OrquestradorCompras em uma VPS Linux única com Docker Compose, Traefik (HTTPS via Cloudflare DNS-01) e backup. É um roteiro de **single-node**: serve para portfólio/demo e uso pessoal, não é uma arquitetura de alta disponibilidade.

> A VPS antiga foi excluída: sem backup externo, o banco, o `.env`, o `sync_state` do scraper e o token OAuth do Gmail foram perdidos. Este guia assume um ambiente novo. A VPS atual já usa Traefik na rede Docker externa `proxy`, com certificados resolvidos por DNS-01 na Cloudflare; os domínios abaixo seguem esse padrão (`compras.fonsecax.dev`).

## 1. Dimensionamento e pré-requisitos

Sugestão mínima:

- 2 vCPU, 2 GB de RAM, 20 GB de disco.
- Ubuntu 24.04 LTS ou Debian 12.
- Domínio/subdomínio apontando para a VPS (ex.: `compras.seudominio.com`).
- Docker Engine + Docker Compose plugin.
- Traefik já rodando na rede externa `proxy` com resolver `letsencrypt` (DNS-01).
- Portas 22, 80 e 443 liberadas no firewall do provedor.

Não exponha as portas `5432` (PostgreSQL), `5190` (API) nem `8080` (frontend) diretamente na internet; o Compose já as publica somente em `127.0.0.1`.

## 2. Preparar a VPS

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y ca-certificates curl git ufw

# Docker oficial
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker "$USER"
# saia e entre novamente para o grupo docker valer

sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw enable
```

Confirme:

```bash
docker version
docker compose version
docker network inspect proxy >/dev/null && echo "rede proxy OK"
```

## 3. DNS

Crie o registro `A` (e `AAAA`, se houver IPv6) de `compras.seudominio.com` apontando para o IP da VPS. Na Cloudflare, o registro pode ficar proxied (nuvem laranja) porque o desafio DNS-01 usa a API da Cloudflare configurada no Traefik. Espere a propagação antes de subir o deploy.

## 4. Clonar o projeto e configurar o ambiente

O repositório é público, então não é necessário token para clonar:

```bash
sudo mkdir -p /opt/orquestrador
sudo chown "$USER":"$USER" /opt/orquestrador
git clone https://github.com/Fonsecax/OrquestradorCompras.git /opt/orquestrador/OrquestradorCompras
cd /opt/orquestrador/OrquestradorCompras

cp .env.example .env
chmod 600 .env
```

Gere valores fortes (não reaproveite os antigos):

```bash
openssl rand -base64 48   # DB_PASSWORD
openssl rand -base64 48   # JWT_KEY
openssl rand -base64 48   # EMAIL_INGESTION_KEY
```

Edite `.env` e ajuste pelo menos:

```dotenv
DB_PASSWORD=<senha-forte>
JWT_KEY=<pelo-menos-32-caracteres>
JWT_ISSUER=OrquestradorAuth
JWT_AUDIENCE=OrquestradorApp
CORS_ALLOWED_ORIGINS=https://compras.seudominio.com
EMAIL_INGESTION_KEY=<chave-forte>
EMAIL_INGESTION_USER_ID=<id-do-usuario-dono-da-caixa>
ORQUESTRADOR_API_URL=https://compras.seudominio.com
ORQUESTRADOR_INTEGRATION_KEY=<mesma-chave-de-EMAIL_INGESTION_KEY>
ORQUESTRADOR_SYNC_STATE_PATH=/var/lib/orquestrador/sync_state.json
ORQUESTRADOR_GMAIL_CREDENTIALS_PATH=/opt/orquestrador/secrets/gmail-credentials.json
ORQUESTRADOR_GMAIL_TOKEN_PATH=/opt/orquestrador/secrets/gmail-token.json
LINKTRACK_USER=<usuario>
LINKTRACK_TOKEN=<token>
COMPRAS_DOMAIN=compras.seudominio.com
```

Para obter o `EMAIL_INGESTION_USER_ID`: crie a conta pelo frontend após subir a stack, faça login e consulte `GET /api/usuarios` com o Bearer token (ou consulte a tabela `"Usuarios"` no PostgreSQL). Depois rode `docker compose up -d` para recriar a API com o id correto. Use uma conta dedicada à importação, se possível.

## 5. Subir a stack

```bash
cd /opt/orquestrador/OrquestradorCompras
docker compose -f docker-compose.yml -f docker-compose.vps.yml up -d --build
docker compose ps
curl -fsS http://127.0.0.1:5190/health
curl -fsS http://127.0.0.1:8080/health
```

O que sobe:

- `tracking_db`: PostgreSQL 15, apenas em `127.0.0.1:5432`, com volume `pgdata` e healthcheck.
- `tracking_api`: ASP.NET Core em `127.0.0.1:5190`, aplica as migrations do EF Core na inicialização.
- `tracking_web`: nginx servindo o frontend estático e fazendo proxy de `/api` e `/health` para a API; conectado à rede `proxy` do Traefik com roteador para `COMPRAS_DOMAIN`.

O worker simulador **não** sobe por padrão. Para uma demo local com ele:

```bash
docker compose --profile demo up -d --build
```

## 6. HTTPS com Traefik

O override `docker-compose.vps.yml` já adiciona as labels do Traefik:

```yaml
traefik.http.routers.orquestrador.rule=Host(`compras.seudominio.com`)
traefik.http.services.orquestrador.loadbalancer.server.port=80
```

Confirme o roteador e o certificado:

```bash
docker logs traefik --tail 50
curl -I https://compras.seudominio.com/health
curl -I https://compras.seudominio.com/
```

O frontend usa `window.location.origin` em produção, então não é mais necessário editar `index.html` para apontar a API: nginx encaminha `/api` no mesmo domínio. Se em algum momento a API ficar em outro subdomínio, edite `Orquestrador.Web/config.js` (arquivo versionado, sem conflito com `git pull`) ou passe `window.ORQUESTRADOR_API_URL` antes de `app.js`.

## 7. OAuth do Gmail (scraper)

O scraper é uma execução **one-shot**: lê os e-mails novos, envia os eventos e o status da sincronização para a API, e encerra. Ele não deve rodar como serviço contínuo. A autenticação do Gmail é separada do login do painel.

1. No Google Cloud Console, crie um projeto e ative a **Gmail API**.
2. Configure a tela de consentimento OAuth (External/Testing) e adicione sua conta como test user.
3. Crie credenciais do tipo **Desktop app** e baixe o JSON.
4. Na VPS, guarde o arquivo fora do repositório:

```bash
sudo mkdir -p /opt/orquestrador/secrets
sudo chown "$USER":"$USER" /opt/orquestrador/secrets
chmod 700 /opt/orquestrador/secrets
# copie o JSON baixado para /opt/orquestrador/secrets/gmail-credentials.json
chmod 600 /opt/orquestrador/secrets/gmail-credentials.json
```

Se o console novo do Google Auth Platform não exibir o botão de baixar JSON, abra o cliente OAuth do tipo Desktop, copie o **Client ID** e o **Client secret** e monte o arquivo com:

```bash
ssh -t vps /opt/orquestrador/configurar-gmail.sh
# cole o Client ID e o Client secret quando pedir; o script salva
# /opt/orquestrador/secrets/gmail-credentials.json com permissão 600.
```

5. Compile o binário do scraper usando o Docker (não é necessário instalar Go na VPS):

```bash
mkdir -p /opt/orquestrador/bin
docker run --rm \
  -v /opt/orquestrador/OrquestradorCompras/Orquestrador.Worker:/src \
  -w /src \
  -v /opt/orquestrador/bin:/out \
  golang:1.25.4-alpine \
  sh -c "CGO_ENABLED=0 go build -o /out/scraper ./cmd/scraper"
chmod 755 /opt/orquestrador/bin/scraper
```

6. Rode a autenticação uma vez em um terminal interativo. Ela imprime uma URL; após autorizar, o navegador redireciona para `http://localhost/?code=...` (é normal a página não abrir). Cole a URL completa da barra de endereços ou apenas o código:

```bash
cd /opt/orquestrador/OrquestradorCompras/Orquestrador.Worker
set -a && . ../.env && set +a
/opt/orquestrador/bin/scraper auth
```

O comando valida o token consultando o perfil do Gmail e o salva em `ORQUESTRADOR_GMAIL_TOKEN_PATH` (modo `600`). Se o terminal não for interativo, ele falha com instrução clara em vez de travar o timer.

Crie `/etc/systemd/system/orquestrador-scraper.service`:

```ini
[Unit]
Description=OrquestradorCompras Gmail scraper

[Service]
Type=oneshot
User=<usuario>
WorkingDirectory=/opt/orquestrador/OrquestradorCompras/Orquestrador.Worker
EnvironmentFile=/opt/orquestrador/OrquestradorCompras/.env
ExecStart=/opt/orquestrador/bin/scraper sync
```

E `/etc/systemd/system/orquestrador-scraper.timer`:

```ini
[Unit]
Description=Executa o scraper do OrquestradorCompras a cada 15 minutos

[Timer]
OnBootSec=2min
OnUnitActiveSec=15min
Persistent=true

[Install]
WantedBy=timers.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now orquestrador-scraper.timer
systemctl list-timers orquestrador-scraper.timer
journalctl -u orquestrador-scraper.service -n 50 --no-pager
```

Depois de cada execução, o frontend mostra em "Leitura de e-mails (Gmail)" a última execução, o último sucesso, quantas mensagens foram encontradas/importadas e eventuais erros. Nunca versione `credentials.json` ou `token.json`.

## 8. Backup (obrigatório)

O que precisa ser salvo:

- banco PostgreSQL (volume `pgdata`);
- cursor do scraper (`ORQUESTRADOR_SYNC_STATE_PATH` ou volume `workerstate`);
- `.env` e arquivos de credenciais OAuth em `/opt/orquestrador/secrets` (guardados com segurança, fora do Git).

Backup diário do banco:

```bash
mkdir -p /opt/orquestrador/backups
docker compose exec -T db pg_dump -U admin TrackingDb | gzip > /opt/orquestrador/backups/db-$(date +%F).sql.gz
find /opt/orquestrador/backups -name 'db-*.sql.gz' -mtime +14 -delete
```

Agende no cron (`crontab -e`):

```cron
15 3 * * * cd /opt/orquestrador/OrquestradorCompras && docker compose exec -T db pg_dump -U admin TrackingDb | gzip > /opt/orquestrador/backups/db-$(date +\%F).sql.gz
```

Teste a restauração em um banco descartável antes de confiar no backup:

```bash
gunzip -c /opt/orquestrador/backups/db-2026-12-28.sql.gz | \
  docker compose exec -T db psql -U admin -d TrackingDb
```

Copie os backups (e o `.env`/segredos, cifrados) para fora da VPS (outro servidor, storage de objetos ou máquina local). Backup só na mesma VPS não protege contra perda da instância.

## 9. Atualizações

```bash
cd /opt/orquestrador/OrquestradorCompras
git pull --ff-only
docker compose -f docker-compose.yml -f docker-compose.vps.yml up -d --build
docker compose ps
curl -fsS http://127.0.0.1:5190/health
curl -fsS https://compras.seudominio.com/health
```

Antes de atualizar, faça um backup. As migrations são aplicadas automaticamente na subida da API; se houver mudança incompatível, restaure o dump.

## 10. Segurança e operação

- Restrinja `CORS_ALLOWED_ORIGINS` ao domínio real do frontend.
- Use chaves diferentes para `JWT_KEY`, `DB_PASSWORD` e `EMAIL_INGESTION_KEY`.
- Não reutilize credenciais antigas; gere tudo novo.
- Mantenha `.env`, `credentials.json` e `token.json` com permissão `600`.
- Não exponha o PostgreSQL nem a API publicamente; o nginx faz o proxy no mesmo domínio.
- Rode `docker compose logs -f api` e `docker compose logs -f web` ao investigar erros; `journalctl -u orquestrador-scraper.service` para o scraper.
- Monitore `GET /health` com um uptime checker.
- Para demo pública, evite conectar seu Gmail pessoal; use uma caixa dedicada ou dados sintéticos.

## 11. Troubleshooting rápido

| Sintoma | Verifique |
|---|---|
| `DB_PASSWORD must be set` | `.env` na raiz do projeto e variáveis obrigatórias preenchidas |
| API não responde | `docker compose ps`, `docker compose logs api`, porta `127.0.0.1:5190` |
| Frontend não abre ou 502 | `docker compose logs web`, rede `proxy` do Traefik, labels e `COMPRAS_DOMAIN` |
| Login retorna 401/429 | credenciais incorretas ou rate limit (10 tentativas/min por IP) |
| Sessão some ao recarregar | `sessionStorage` é por aba; faça login novamente |
| Erro de CORS no navegador | use o frontend em `https://compras.seudominio.com` (proxy mesmo domínio) ou ajuste `CORS_ALLOWED_ORIGINS` / `config.js` |
| Scraper falha com token ausente | rode `scraper auth` manualmente com `ORQUESTRADOR_GMAIL_TOKEN_PATH` correto |
| Scraper falha com 401 na API | `ORQUESTRADOR_INTEGRATION_KEY` diferente de `EMAIL_INGESTION_KEY` |
| Scraper não acha e-mails | OAuth revogado/expirado, escopo de leitura, `EMAIL_INGESTION_USER_ID` incorreto ou cursor em `sync_state.json` |
| Gmail retorna `403 rateLimitExceeded` / `Quota exceeded` | o scraper já espaça chamadas (`ORQUESTRADOR_GMAIL_REQUEST_DELAY_MS`, padrão 300 ms) e repete com espera; se persistir, aumente o atraso para 500–1000 ms e aguarde o próximo ciclo |
| Certificado TLS não emitido | DNS ainda não propagou, token Cloudflare ou rede `proxy`/Traefik |

## 12. Checklist final

- [ ] DNS de `compras` apontando para a VPS e Traefik com resolver `letsencrypt`.
- [ ] Secrets novos em `.env` com permissão `600`.
- [ ] `docker compose -f docker-compose.yml -f docker-compose.vps.yml up -d --build` saudável e `/health` respondendo localmente e via HTTPS.
- [ ] Conta criada pelo frontend e `EMAIL_INGESTION_USER_ID` atualizado.
- [ ] OAuth do Gmail executado com `scraper auth` e timer do scraper ativo.
- [ ] Painel exibindo status da leitura do Gmail sem erros.
- [ ] Backups diários saindo da VPS.
- [ ] Restauração de backup testada.
