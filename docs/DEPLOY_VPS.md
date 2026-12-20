# Deploy em VPS (guia operacional)

Guia para colocar o OrquestradorCompras em uma VPS Linux única, com Docker Compose, HTTPS e backup. É um roteiro de **single-node**: serve para portfólio/demo e uso pessoal, não é uma arquitetura de alta disponibilidade.

> A VPS antiga foi excluída: sem backup externo, o banco, o `.env`, o `sync_state` do scraper e o token OAuth do Gmail foram perdidos. Este guia assume um ambiente novo.

## 1. Dimensionamento e pré-requisitos

Sugestão mínima:

- 2 vCPU, 2 GB de RAM, 20 GB de disco.
- Ubuntu 24.04 LTS ou Debian 12.
- Domínio próprio (ex.: `app.seudominio.com` e `api.seudominio.com`).
- Docker Engine + Docker Compose plugin.
- Portas 22, 80 e 443 liberadas no firewall do provedor.

Não exponha as portas `5432` (PostgreSQL) nem a `8080` do frontend diretamente na internet.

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
```

## 3. DNS

Crie os registros `A` (e `AAAA`, se houver IPv6) apontando para o IP da VPS:

| Nome | Tipo | Valor |
|---|---|---|
| `app.seudominio.com` | A | IP da VPS |
| `api.seudominio.com` | A | IP da VPS |

Espere a propagação antes de pedir o certificado TLS.

## 4. Clonar o projeto e configurar o ambiente

O repositório agora é público, então não é necessário token para clonar:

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
CORS_ALLOWED_ORIGINS=https://app.seudominio.com
EMAIL_INGESTION_KEY=<chave-forte>
EMAIL_INGESTION_USER_ID=<id-do-usuario-dono-da-caixa>
ORQUESTRADOR_API_URL=https://api.seudominio.com
ORQUESTRADOR_INTEGRATION_KEY=<mesma-chave-de-EMAIL_INGESTION_KEY>
ORQUESTRADOR_SYNC_STATE_PATH=/var/lib/orquestrador/sync_state.json
LINKTRACK_USER=<usuario>
LINKTRACK_TOKEN=<token>
ALLOW_DEMO_LOGIN=false
```

Para obter o `EMAIL_INGESTION_USER_ID`: crie a conta pelo frontend, faça login e consulte `GET /api/usuarios` com o Bearer token, ou consulte a tabela `"Usuarios"` no PostgreSQL. Use uma conta dedicada à importação.

## 5. Subir a stack

```bash
cd /opt/orquestrador/OrquestradorCompras
docker compose up -d --build
docker compose ps
curl -fsS http://127.0.0.1:5190/health
```

A API roda em `127.0.0.1:5190` e aplica as migrations do EF Core na inicialização. O PostgreSQL fica em `127.0.0.1:5432`, acessível apenas pela VPS.

O worker simulador **não** sobe por padrão. Para uma demo local com ele:

```bash
docker compose --profile demo up -d --build
```

## 6. Frontend e HTTPS com Caddy

Instale o Caddy:

```bash
sudo apt install -y debian-keyring debian-archive-keyring apt-transport-https
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | sudo gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' | sudo tee /etc/apt/sources.list.d/caddy-stable.list
sudo apt update && sudo apt install -y caddy
```

Edite `/etc/caddy/Caddyfile`:

```caddyfile
app.seudominio.com {
    root * /opt/orquestrador/OrquestradorCompras/Orquestrador.Web
    file_server
    encode gzip
}

api.seudominio.com {
    reverse_proxy 127.0.0.1:5190
    encode gzip
}
```

Valide e recarregue:

```bash
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
sudo systemctl status caddy
```

O Caddy obtém e renova o certificado automaticamente.

### Apontar o frontend para a API

O frontend é estático e lê `window.ORQUESTRADOR_API_URL`. Edite `Orquestrador.Web/index.html` e insira, **antes** de `app.js`:

```html
<script>window.ORQUESTRADOR_API_URL = "https://api.seudominio.com";</script>
<script src="app.js"></script>
```

Atenção: essa alteração é local da VPS; um `git pull` pode conflitar. Se for atualizar com frequência, prefira transformar isso em um `config.js` não versionado e referenciá-lo no HTML.

Teste:

```bash
curl -I https://api.seudominio.com/health
```

## 7. OAuth do Gmail (scraper)

O scraper é uma execução **one-shot**: lê os e-mails novos e encerra. Ele não deve rodar como serviço contínuo.

1. No Google Cloud Console, crie um projeto e ative a **Gmail API**.
2. Configure a tela de consentimento OAuth (External/Testing) e adicione sua conta como test user.
3. Crie credenciais do tipo **Desktop app** e baixe o JSON.
4. Na VPS, coloque o arquivo em `Orquestrador.Worker/cmd/scraper/credentials.json` (modo `600`).
5. Execute uma vez de forma interativa para gerar `token.json`:

```bash
cd /opt/orquestrador/OrquestradorCompras/Orquestrador.Worker
go run ./cmd/scraper
```

O comando imprime uma URL, pede o código de autorização e salva `cmd/scraper/token.json`. Depois, compile o binário:

```bash
go build -o /opt/orquestrador/bin/scraper ./cmd/scraper
```

Crie `/etc/systemd/system/orquestrador-scraper.service`:

```ini
[Unit]
Description=OrquestradorCompras Gmail scraper

[Service]
Type=oneshot
User=<usuario>
WorkingDirectory=/opt/orquestrador/OrquestradorCompras/Orquestrador.Worker
EnvironmentFile=/opt/orquestrador/OrquestradorCompras/.env
ExecStart=/opt/orquestrador/bin/scraper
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

Nunca versione `credentials.json` ou `token.json`.

## 8. Backup (obrigatório)

O que precisa ser salvo:

- banco PostgreSQL (volume `pgdata`);
- cursor do scraper (`/var/lib/orquestrador/sync_state.json` ou volume `workerstate`);
- `.env` e arquivos de credenciais OAuth (guardados com segurança, fora do Git).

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
gunzip -c /opt/orquestrador/backups/db-2026-12-19.sql.gz | \
  docker compose exec -T db psql -U admin -d TrackingDb
```

Copie os backups para fora da VPS (outro servidor, storage de objetos ou máquina local). Backup só na mesma VPS não protege contra perda da instância.

## 9. Atualizações

```bash
cd /opt/orquestrador/OrquestradorCompras
git pull --ff-only
docker compose up -d --build
docker compose ps
curl -fsS http://127.0.0.1:5190/health
```

Antes de atualizar, faça um backup. As migrations são aplicadas automaticamente na subida da API; se houver mudança incompatível, restaure o dump.

## 10. Segurança e operação

- Mantenha `ALLOW_DEMO_LOGIN=false`.
- Restrinja `CORS_ALLOWED_ORIGINS` ao domínio real do frontend.
- Use chaves diferentes para `JWT_KEY`, `DB_PASSWORD` e `EMAIL_INGESTION_KEY`.
- Não reutilize credenciais antigas; gere tudo novo.
- Mantenha `.env`, `credentials.json` e `token.json` com permissão `600`.
- Não exponha o PostgreSQL publicamente.
- Rode `docker compose logs -f api` e `journalctl -u caddy` ao investigar erros.
- Monitore `GET /health` com um uptime checker.
- Para demo pública, evite conectar seu Gmail pessoal; use uma caixa dedicada ou dados sintéticos.

## 11. Troubleshooting rápido

| Sintoma | Verifique |
|---|---|
| `DB_PASSWORD must be set` | `.env` na raiz do projeto e variáveis obrigatórias preenchidas |
| API não responde | `docker compose ps`, `docker compose logs api`, porta `127.0.0.1:5190` |
| Erro de CORS no navegador | `CORS_ALLOWED_ORIGINS` com o domínio exato do frontend |
| Frontend chama `localhost:5190` | `window.ORQUESTRADOR_API_URL` não foi definido antes de `app.js` |
| Scraper falha com 401 | `ORQUESTRADOR_INTEGRATION_KEY` diferente de `EMAIL_INGESTION_KEY` |
| Scraper não acha e-mails | OAuth expirado, escopo de leitura ou cursor em `sync_state.json` |
| Certificado TLS não emitido | DNS ainda não propagou ou portas 80/443 fechadas |

## 12. Checklist final

- [ ] DNS de `app` e `api` apontando para a VPS.
- [ ] Secrets novos em `.env` com permissão `600`.
- [ ] `docker compose up -d --build` saudável e `/health` respondendo.
- [ ] HTTPS válido nos dois domínios.
- [ ] Frontend apontando para a API pública.
- [ ] OAuth do Gmail refeito e timer do scraper ativo.
- [ ] Backups diários saindo da VPS.
- [ ] Restauração de backup testada.
