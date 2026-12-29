# Segurança

- Nenhum segredo deve ser versionado; use `.env` ou um secret manager.
- Credenciais antigas do histórico foram redigidas localmente e devem ser revogadas no provedor.
- A API exige JWT configurado, restringe CORS, aplica rate limit por IP no login e retorna `ProblemDetails` sem stack trace.
- O frontend guarda o JWT apenas em `sessionStorage`, valida em `/api/auth/me` e renderiza dados da API com `textContent` (sem `innerHTML`), além de enviar CSP e headers de segurança via nginx.
- Tokens do LinkTrack e OAuth são lidos por configuração e não pelo código.
- Credenciais OAuth do Gmail (`credentials.json`/`token.json`) e o cursor de sincronização ficam fora do Git, com permissão `600`, e não são expostos ao frontend.
- A importação de e-mails usa chave de integração comparada em tempo constante; o status de sincronização é por usuário.
- Relatos de vulnerabilidade devem ser enviados privadamente, sem incluir segredos.
