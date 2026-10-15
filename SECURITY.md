# Segurança

- Nenhum segredo deve ser versionado; use `.env` ou um secret manager.
- Credenciais antigas do histórico foram redigidas localmente e devem ser revogadas no provedor.
- A API exige JWT configurado, restringe CORS e aplica rate limit no login.
- Tokens do LinkTrack e OAuth são lidos por configuração e não pelo código.
- Tokens do scraper ficam fora do Git e não são persistidos pelo frontend.
- Relatos de vulnerabilidade devem ser enviados privadamente, sem incluir segredos.
