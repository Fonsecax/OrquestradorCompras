# OrquestradorCompras — escopo de finalização

## 1. Direção do produto

O produto deve consolidar compras feitas em diferentes lojas e aplicativos em uma única visão, usando a caixa de entrada do usuário como fonte de eventos. O usuário conecta um provedor de e-mail, o sistema identifica mensagens de pedido, pagamento e entrega, normaliza os dados e apresenta uma linha do tempo de cada compra.

O rastreio de pacotes é uma parte do produto, não o produto inteiro.

### Proposta de valor

> “Entenda tudo o que você comprou, onde está cada pedido e o que aconteceu depois da compra — sem procurar em vários sites, apps ou e-mails.”

## 2. Estado atual identificado

### Já existe e está validado

- API em ASP.NET Core com Entity Framework e PostgreSQL.
- Entidades de usuário e pacote, migrations e endpoints básicos.
- Cadastro/login com JWT e senha PBKDF2-SHA512.
- Worker em Go que atualiza status periodicamente.
- Interface web estática com cadastro, login, compras e histórico de pacotes.
- Importação idempotente de e-mails por chave de integração, incluindo proteção contra concorrência.
- Testes automatizados de senha e ingestão, além de CI para API e worker.
- Dockerfiles e `docker-compose` para API, worker e banco.

### O que ainda está em evolução

- A integração Gmail ainda usa execução local com OAuth; falta sincronização incremental persistida e revogação pela interface.
- O worker atualiza rastreios conforme os serviços configurados, mas ainda precisa de observabilidade e backoff mais completo.
- Itens e detalhes avançados de pedido ainda precisam ser expandidos na interface.
- O histórico é um JSON bruto, sem contrato de domínio ou auditoria.
- A interface já autentica sem colagem manual de JWT.

## 3. Riscos imediatos — corrigir antes de publicar

1. **Revogar e substituir credenciais expostas.** Há credenciais de banco presentes em `appsettings.Development.json`, no `docker-compose.yml` e no ambiente local. Elas não devem ser reutilizadas, mesmo que o repositório seja privado hoje.
2. **Corrigir nomes de configuração.** A API lê `Jwt:*`, enquanto o compose injeta `JwtSettings__*`; isso pode fazer o container falhar ou usar configuração inesperada.
3. **Remover senha fixa do compose.** Usar somente variáveis obrigatórias, arquivo `.env.example` sem segredos e secret manager em produção.
4. **Restringir CORS.** Substituir `AllowAnyOrigin` por origens configuráveis.
5. **Remover `RequireHttpsMetadata = false` fora de desenvolvimento.**
6. **Corrigir o login.** Criar cadastro/login com senha armazenada com hash ou, preferencialmente para a integração de e-mail, OAuth 2.0 com PKCE.
7. **Não expor usuários.** O endpoint `GET /api/Usuarios` está público e retorna dados pessoais.
8. **Tratar claims inválidas.** Usar `Guid.TryParse` em vez de `Guid.Parse` nos controllers.
9. **Revisar dependências periodicamente.** O build atual está sem avisos; a versão do provider PostgreSQL está alinhada ao EF Core suportado.

## 4. Modelo de domínio alvo

Separar o conceito de compra do conceito de entrega:

- `User`: conta, preferências e consentimento.
- `EmailConnection`: provedor, e-mail externo, tokens criptografados, escopos e última sincronização.
- `Order`: loja, identificador externo, data, moeda, subtotal, frete, desconto, total e status.
- `OrderItem`: produto, quantidade, preço, imagem e URL.
- `Shipment`: código de rastreio, transportadora, destino e status atual.
- `TrackingEvent`: status normalizado, status original, local, data do evento e fonte.
- `EmailMessage`: ID externo, remetente, assunto, data, hash e classificação; nunca armazenar o corpo completo por padrão.
- `SyncJob`: início, fim, cursor, quantidade processada, falhas e retry.

Regras essenciais:

- Um pedido pode ter vários pacotes.
- Um pacote pode ter vários eventos, mas eventos devem ser idempotentes.
- E-mails repetidos não podem criar pedidos duplicados.
- Status externos devem ser mapeados para um enum/status normalizado sem perder o valor original.
- Datas devem ser armazenadas em UTC e exibidas no fuso do usuário.
- Dados extraídos com baixa confiança devem ser marcados para revisão, não apresentados como fato.

## 5. Arquitetura recomendada

```text
Provedor de e-mail (OAuth)
          |
   Sync de mensagens
          |
 Classificador/extrator
          |
 Normalizador idempotente ---> Orders / Shipments / Events
          |                              |
      Dead-letter                    API REST
                                         |
                              Web app / dashboard
```

Para a primeira versão pública, manter o monólito modular é uma decisão melhor do que dividir cedo em muitos serviços. A separação API + worker já existe e pode evoluir para filas somente quando houver volume ou necessidade real de reprocessamento.

## 6. Roadmap por fases

### Fase 0 — recuperar a base e proteger o projeto

- Revogar segredos e limpar configurações.
- Padronizar `Jwt`, connection strings e variáveis de ambiente.
- Adicionar README, `.env.example`, licença MIT, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md` e `SECURITY.md`.
- Definir versão do .NET/Go suportada e health checks.
- Configurar CI com build, testes, lint e auditoria de dependências.

**Pronto quando:** um clone novo sobe sem segredo embutido e o pipeline valida o projeto.

### Fase 1 — transformar pacote em produto de rastreio confiável

- DTOs consistentes, paginação, filtros e endpoints de detalhe.
- CRUD seguro de pacotes e exclusão/arquivamento.
- Histórico tipado e tabela de eventos.
- Worker real com interface de transportadora, retry, timeout e idempotência.
- Testes unitários, integração com PostgreSQL e contrato da API.
- Dashboard sem colagem manual de JWT, com sessão real.

**Pronto quando:** um usuário consegue cadastrar e acompanhar pacotes com dados determinísticos e cobertura dos fluxos críticos.

### Fase 2 — ingestão de e-mails como diferencial

- OAuth 2.0 para Gmail primeiro; arquitetura de adaptador para Outlook depois.
- Leitura incremental por cursor/ID e escopo mínimo somente leitura.
- Classificador de mensagens: pedido, pagamento, envio, entrega, cancelamento e irrelevante.
- Extratores por loja usando regras/testes com fixtures anonimizadas.
- Pipeline idempotente e tela de revisão para extrações incertas.
- Logs estruturados sem tokens, corpos de e-mail ou dados sensíveis.

**Pronto quando:** uma conta conectada consegue importar compras reais sem duplicatas e o usuário pode desconectar/apagar os dados.

### Fase 3 — experiência de produto

- Visão geral com total comprado, pedidos ativos, entregues e atrasados.
- Busca e filtros por loja, período, status e categoria.
- Detalhe da compra com itens, valores, e-mails relacionados e pacotes.
- Notificações configuráveis para mudança de status e atraso.
- Responsividade, acessibilidade, estados vazios e tratamento de erros.
- Exportação dos dados e exclusão completa da conta.

### Fase 4 — versão open source apresentável

- Documentação de arquitetura e decisões técnicas.
- Diagrama de fluxo e screenshots/GIF da aplicação.
- Dataset sintético para demonstração local.
- Guia “quick start” em menos de 10 minutos.
- Exemplos de integração e instruções para criar um novo parser de loja.
- Roadmap público, issues com labels e releases semânticos.
- Demo hospedada com dados fictícios, quando houver infraestrutura segura.

## 7. Revisão técnica prioritária

### API

- Adicionar `ProblemDetails`, validação consistente e tratamento global de exceções.
- Separar controllers, casos de uso e persistência.
- Usar `AsNoTracking`, paginação e índices para consultas de usuário.
- Garantir unicidade por usuário + identificador externo.
- Implementar autorização por recurso, não apenas `[Authorize]`.
- Adicionar rate limiting, correlation ID e health checks.

### Worker

- Trocar polling fixo sem controle por scheduler configurável.
- Não simular status na versão de produção.
- Processar em lotes, com cancelamento, timeout e backoff.
- Registrar métricas de sucesso, falha, duração e itens processados.
- Evitar atualizar o mesmo pacote simultaneamente em múltiplas instâncias.

### Front-end

- Remover token manual da UX.
- Escapar conteúdo ou usar criação segura de nós; atualmente valores vindos da API são interpolados em `innerHTML`.
- Não mutar o histórico original com `reverse()`.
- Centralizar URL da API e estados de autenticação.
- Adicionar testes de renderização e acessibilidade.

## 8. Definition of Done da versão 1.0

- Usuário conecta o e-mail via OAuth e revoga o acesso.
- Compras são importadas de forma incremental e idempotente.
- Cada compra mostra loja, data, itens, total, status e pacotes relacionados.
- Eventos de rastreio têm fonte, horário UTC e status normalizado.
- Falhas de parsing ficam visíveis para diagnóstico sem vazar dados.
- Existe cobertura dos fluxos de autenticação, ingestão, deduplicação e autorização.
- CI verde, dependências auditadas e nenhum segredo no repositório.
- README permite executar o demo localmente com dados sintéticos.
- Usuário consegue exportar e excluir seus dados.

## 9. Narrativa para o portfólio

O projeto deve ser apresentado como um caso de engenharia de produto, não como “uma API de rastreio”. O destaque é o problema de normalizar eventos heterogêneos de várias lojas e transportadoras, com privacidade, idempotência e observabilidade.

Uma publicação forte pode mostrar:

1. O problema e o protótipo inicial.
2. A decisão de usar e-mail como fonte universal de eventos.
3. O pipeline de ingestão e normalização.
4. Como duplicatas, baixa confiança e falhas são tratadas.
5. Testes, métricas e decisões de segurança.
6. Uma demo reproduzível e o convite para contribuições.

## 10. Ordem recomendada para retomar o trabalho

1. Segurança e limpeza de configuração.
2. README + CI + testes mínimos.
3. Autenticação real e autorização por usuário.
4. Modelo `Order`/`Shipment`/`TrackingEvent`.
5. Worker com integração abstrata e idempotência.
6. OAuth de e-mail e ingestão incremental.
7. Dashboard de compras e documentação pública.

Essa ordem preserva o que já foi construído, reduz risco de retrabalho e cria entregas publicáveis em cada etapa.
