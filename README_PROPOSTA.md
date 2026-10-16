# OrquestradorCompras — proposta do sistema

## O problema

Uma pessoa compra em marketplaces, lojas próprias, aplicativos e redes sociais ao mesmo tempo. Cada pedido fica preso a um e-mail, aplicativo, site e transportadora diferentes. O usuário sabe que comprou, mas precisa procurar manualmente onde está cada pedido.

## A proposta

O OrquestradorCompras transforma a caixa de entrada em uma central pessoal de compras. O usuário conecta seu e-mail, e o sistema identifica mensagens de pedido, pagamento, envio, entrega, cancelamento e devolução. Essas informações são normalizadas em uma visão única com pedido, itens, pacotes e linha do tempo.

> Uma única visão para tudo o que foi comprado, tudo o que está a caminho e tudo o que já chegou.

## Público

- Pessoas que compram em vários sites e aplicativos.
- Usuários que acompanham muitas entregas simultaneamente.
- Consumidores que precisam recuperar comprovantes e detalhes rapidamente.
- Pessoas que desejam consultar seu histórico de compras.

## Como funciona

1. O usuário conecta o provedor de e-mail com permissão somente leitura.
2. O sistema classifica mensagens relacionadas a compras.
3. Um pipeline extrai loja, pedido, itens, valores, rastreio e eventos.
4. Os dados são normalizados e deduplicados.
5. O dashboard mostra o estado geral e o detalhe de cada compra.
6. Atualizações de rastreio alimentam a linha do tempo.

## Diferenciais

### Fonte universal

O e-mail funciona como uma camada comum entre lojas que não possuem integração entre si.

### Compra não é pacote

Uma compra pode ter vários itens e vários pacotes. O modelo preserva essa relação em vez de tratar cada rastreio como uma compra isolada.

### Privacidade por padrão

O acesso deve usar escopo mínimo, sincronização incremental, tokens protegidos e opção de desconectar e apagar os dados.

### Transparência

Extrações de baixa confiança devem ser sinalizadas para revisão, não apresentadas como fatos.

## Benefícios

- Menos tempo procurando pedidos.
- Visão consolidada de compras ativas e atrasadas.
- Histórico fácil de consultar.
- Acesso rápido a valores, itens, lojas e comprovantes.
- Mais controle sobre os próprios dados.

## Visão de produto

### Primeira versão

- Dashboard de pedidos e pacotes.
- Busca e filtros por loja, período e status.
- Linha do tempo de rastreio.
- Conexão Gmail com leitura incremental.
- Importação idempotente, sem duplicatas.

### Evolução

- Suporte a Outlook e outros provedores.
- Detecção de atrasos e previsão de entrega.
- Alertas configuráveis.
- Categorias e análise de gastos.
- Exportação de dados.
- Plugins de parser para novas lojas.
- API pública para integrações da comunidade.

## O que o projeto demonstra

O OrquestradorCompras é um estudo prático de engenharia de produto que combina integração externa, processamento de dados não estruturados, normalização, autenticação, privacidade, processamento assíncrono e experiência de usuário orientada a uma necessidade real.

## Princípios

1. Privacidade por padrão.
2. Dados com origem e confiança rastreáveis.
3. Idempotência no reprocessamento.
4. Execução local e extensibilidade open source.
5. Evolução incremental, começando pelo Gmail.

## Métricas de sucesso

- Precisão da classificação de e-mails.
- Pedidos importados sem revisão manual.
- Duplicatas evitadas.
- Tempo entre e-mail e dashboard.
- Integrações contribuídas pela comunidade.
- Tempo para executar a demo local.

## Convite

O projeto está aberto para contribuições em parsers de lojas, conectores de e-mail e transportadoras, acessibilidade e experiência. Para começar, leia o [README técnico](README.md) e [SECURITY.md](SECURITY.md).
