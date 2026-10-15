# Segurança

## Estado atual

- Segredos são fornecidos por variáveis de ambiente e não devem ser gravados no repositório.
- A API exige uma chave JWT com pelo menos 32 caracteres.
- CORS aceita somente origens configuradas.
- O login de demonstração está desativado por padrão.
- A API e o worker são executados sem privilégios administrativos nos containers.
- O banco é publicado somente em `127.0.0.1` no ambiente local.

## Segredos que apareceram no histórico

Versões anteriores do repositório continham credenciais de banco. Elas devem ser consideradas comprometidas e revogadas no provedor, mesmo que os arquivos atuais estejam limpos. A remoção do arquivo atual não remove dados de commits antigos; a limpeza do histórico deve ser feita em uma janela própria, com backup e coordenação com quem tiver clones.

## Relato de vulnerabilidade

Não abra uma issue pública com credenciais, tokens ou dados pessoais. Envie um relato privado aos mantenedores com passos de reprodução, impacto e evidências mínimas. Nunca inclua segredos reais no relato.
