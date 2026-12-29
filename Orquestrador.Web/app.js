document.addEventListener('DOMContentLoaded', () => {
    const API_BASE_URL = resolveApiBaseUrl();
    const TOKEN_KEY = 'orquestrador.token';

    const loggedOutView = document.getElementById('loggedOutView');
    const loggedInView = document.getElementById('loggedInView');
    const authForm = document.getElementById('authForm');
    const authTitle = document.getElementById('authTitle');
    const nameField = document.getElementById('nameField');
    const nameInput = document.getElementById('nameInput');
    const emailInput = document.getElementById('emailInput');
    const passwordInput = document.getElementById('passwordInput');
    const passwordHint = document.getElementById('passwordHint');
    const btnSubmit = document.getElementById('btnSubmit');
    const btnToggleMode = document.getElementById('btnToggleMode');
    const authMessage = document.getElementById('authMessage');
    const sessionEmail = document.getElementById('sessionEmail');
    const sessionMessage = document.getElementById('sessionMessage');
    const btnAtualizar = document.getElementById('btnAtualizar');
    const btnLogout = document.getElementById('btnLogout');
    const btnExportar = document.getElementById('btnExportar');
    const btnExcluir = document.getElementById('btnExcluir');
    const dashboard = document.getElementById('dashboard');
    const dashboardMessage = document.getElementById('dashboardMessage');
    const loading = document.getElementById('loading');
    const syncPanel = document.getElementById('syncPanel');
    const statsContainer = document.getElementById('statsContainer');
    const packageCount = document.getElementById('packageCount');
    const pacotesContainer = document.getElementById('pacotesContainer');
    const packageSearch = document.getElementById('packageSearch');
    const packageStatusFilter = document.getElementById('packageStatusFilter');
    const purchaseCount = document.getElementById('purchaseCount');
    const comprasContainer = document.getElementById('comprasContainer');
    const purchaseSearch = document.getElementById('purchaseSearch');
    const lastUpdate = document.getElementById('lastUpdate');
    const connectionDot = document.getElementById('connectionDot');
    const connectionLabel = document.getElementById('connectionLabel');
    const packageForm = document.getElementById('packageForm');
    const purchaseForm = document.getElementById('purchaseForm');
    const manualMessage = document.getElementById('manualMessage');

    let token = sessionStorage.getItem(TOKEN_KEY) || '';
    let authMode = 'login';
    let refreshTimer;
    let lastSummary = null;
    let lastPurchases = [];
    let syncData = null;
    const detailCache = new Map();
    const expandedPurchases = new Set();

    function resolveApiBaseUrl() {
        const configured = (window.ORQUESTRADOR_API_URL || '').trim();
        if (configured) return configured.replace(/\/+$/, '');
        const { hostname, origin } = window.location;
        if (hostname === 'localhost' || hostname === '127.0.0.1') return 'http://localhost:5190';
        return origin;
    }

    class ApiError extends Error {
        constructor(message, status) {
            super(message);
            this.status = status;
        }
    }

    async function readErrorPayload(response) {
        try {
            const contentType = response.headers.get('content-type') || '';
            if (!contentType.includes('json')) {
                const text = (await response.text()).trim();
                return text || `Erro ${response.status}`;
            }
            const body = await response.json();
            if (typeof body === 'string') return body;
            if (body.errors && typeof body.errors === 'object') {
                const messages = Object.values(body.errors).flat().filter(Boolean);
                if (messages.length) return messages.join(' ');
            }
            return body.detail || body.title || body.message || `Erro ${response.status}`;
        } catch (error) {
            return `Erro ${response.status}`;
        }
    }

    async function apiFetch(path, options = {}) {
        const headers = new Headers(options.headers || {});
        if (token) headers.set('Authorization', `Bearer ${token}`);
        if (options.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json');
        const response = await fetch(`${API_BASE_URL}${path}`, { ...options, headers });
        if (!response.ok) throw new ApiError(await readErrorPayload(response), response.status);
        if (response.status === 204) return null;
        return response.json();
    }

    function setAuthMode(mode) {
        authMode = mode;
        const isRegister = mode === 'register';
        nameField.classList.toggle('hidden', !isRegister);
        passwordHint.classList.toggle('hidden', !isRegister);
        passwordInput.autocomplete = isRegister ? 'new-password' : 'current-password';
        btnSubmit.textContent = isRegister ? 'Criar conta' : 'Entrar';
        btnToggleMode.textContent = isRegister ? 'Já tenho conta' : 'Criar conta';
        authTitle.textContent = isRegister ? 'Crie sua conta' : 'Acesse seu painel';
        showAuthMessage('');
    }

    function showAuthMessage(message, error = false) {
        authMessage.textContent = message;
        authMessage.className = `auth-message${error ? ' error' : ''}`;
    }

    function showSessionMessage(message, error = false) {
        sessionMessage.textContent = message;
        sessionMessage.className = `auth-message${error ? ' error' : ''}`;
    }

    function showDashboardMessage(message, error = true) {
        if (!message) {
            dashboardMessage.textContent = '';
            dashboardMessage.classList.add('hidden');
            return;
        }
        dashboardMessage.textContent = message;
        dashboardMessage.className = `notice${error ? ' error' : ''}`;
    }

    function setAuthBusy(busy) {
        btnSubmit.disabled = busy;
        btnToggleMode.disabled = busy;
    }

    function setLoggedIn(user) {
        sessionEmail.textContent = user?.email || '';
        loggedOutView.classList.add('hidden');
        loggedInView.classList.remove('hidden');
        dashboard.classList.remove('hidden');
        showDashboardMessage('');
    }

    function encerrarSessao(message, isError = false) {
        token = '';
        sessionStorage.removeItem(TOKEN_KEY);
        clearTimeout(refreshTimer);
        lastSummary = null;
        lastPurchases = [];
        syncData = null;
        detailCache.clear();
        expandedPurchases.clear();
        loggedOutView.classList.remove('hidden');
        loggedInView.classList.add('hidden');
        dashboard.classList.add('hidden');
        statsContainer.replaceChildren();
        pacotesContainer.replaceChildren();
        comprasContainer.replaceChildren();
        syncPanel.replaceChildren();
        emailInput.value = '';
        passwordInput.value = '';
        nameInput.value = '';
        connectionDot.classList.remove('online');
        connectionLabel.textContent = 'Entre para sincronizar';
        setAuthMode('login');
        showAuthMessage(message, isError);
    }

    async function autenticar(registrar) {
        const email = emailInput.value.trim();
        const password = passwordInput.value;
        const nome = nameInput.value.trim() || email.split('@')[0] || 'Usuário';

        if (!email || !password) {
            showAuthMessage('Informe e-mail e senha.', true);
            return;
        }
        if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            showAuthMessage('Informe um e-mail válido.', true);
            return;
        }
        if (registrar && password.length < 12) {
            showAuthMessage('A senha precisa ter pelo menos 12 caracteres.', true);
            return;
        }

        setAuthBusy(true);
        showAuthMessage(registrar ? 'Criando sua conta...' : 'Entrando...');
        try {
            if (registrar) {
                await apiFetch('/api/auth/register', {
                    method: 'POST',
                    body: JSON.stringify({ nome, email, password })
                });
            }
            const body = await apiFetch('/api/auth/login', {
                method: 'POST',
                body: JSON.stringify({ email, password })
            });
            token = body.token;
            sessionStorage.setItem(TOKEN_KEY, token);
            setLoggedIn(body.user);
            passwordInput.value = '';
            showSessionMessage(registrar ? 'Conta criada e conectada.' : 'Conectado com segurança.');
            await carregarDados(true);
        } catch (error) {
            showAuthMessage(error.message, true);
        } finally {
            setAuthBusy(false);
        }
    }

    async function exportarDados() {
        try {
            const response = await fetch(`${API_BASE_URL}/api/usuarios/me/export`, {
                headers: { 'Authorization': `Bearer ${token}` }
            });
            if (response.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
            if (!response.ok) throw new Error(await readErrorPayload(response));
            const blob = await response.blob();
            const url = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = url;
            link.download = 'orquestrador-meus-dados.json';
            document.body.appendChild(link);
            link.click();
            link.remove();
            URL.revokeObjectURL(url);
            showSessionMessage('Exportação gerada.');
        } catch (error) {
            showSessionMessage(error.message, true);
        }
    }

    async function excluirConta() {
        if (!window.confirm('Excluir sua conta e todos os dados importados? Esta ação não pode ser desfeita.')) return;
        try {
            await apiFetch('/api/usuarios/me', { method: 'DELETE' });
            encerrarSessao('Conta excluída.');
        } catch (error) {
            if (error.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
            showSessionMessage(error.message, true);
        }
    }

    async function carregarDados(mostrarEstado) {
        if (!token) return;
        if (mostrarEstado) loading.classList.remove('hidden');
        btnAtualizar.disabled = true;
        btnAtualizar.textContent = 'Carregando...';

        try {
            const [summaryResponse, purchasesResponse, syncResponse] = await Promise.all([
                apiFetch('/api/pacotes/status-consultor'),
                apiFetch('/api/compras'),
                apiFetch('/api/importacao/status').catch(() => null)
            ]);
            lastSummary = summaryResponse;
            lastPurchases = Array.isArray(purchasesResponse) ? purchasesResponse : [];
            syncData = syncResponse;
            showDashboardMessage('');
            renderizarResumo(lastSummary);
            renderizarPacotesFiltrados();
            renderizarComprasFiltradas();
            renderizarSyncStatus(syncData);
            connectionDot.classList.add('online');
            connectionLabel.textContent = 'Atualização automática ativa';
            clearTimeout(refreshTimer);
            refreshTimer = setTimeout(() => carregarDados(false), 15000);
        } catch (error) {
            if (error.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
            connectionDot.classList.remove('online');
            connectionLabel.textContent = 'Falha na conexão';
            showDashboardMessage(error.message);
        } finally {
            loading.classList.add('hidden');
            btnAtualizar.disabled = false;
            btnAtualizar.textContent = 'Atualizar';
        }
    }

    function renderizarResumo(resumo) {
        const stats = [
            ['Total de pacotes', resumo.totalPacotes, 'em acompanhamento', 'total'],
            ['A caminho', resumo.emTransito, 'em trânsito', 'transit'],
            ['Chegando hoje', resumo.proximosDaEntrega, 'saiu para entrega', 'near'],
            ['Entregues', resumo.entregues, 'finalizados', 'done']
        ];
        statsContainer.replaceChildren(...stats.map(([label, value, detail, type]) => {
            const article = document.createElement('article');
            article.className = `stat-card ${type}`;
            const span = document.createElement('span');
            span.textContent = label;
            const strong = document.createElement('strong');
            strong.textContent = value ?? 0;
            const small = document.createElement('small');
            small.textContent = detail;
            article.append(span, strong, small);
            return article;
        }));
        lastUpdate.textContent = `Última leitura: ${formatDateTime(resumo.atualizadoEm)}`;
    }

    function renderizarPacotesFiltrados() {
        const lista = Array.isArray(lastSummary?.pacotes) ? lastSummary.pacotes : [];
        const termo = packageSearch.value.trim().toLowerCase();
        const status = packageStatusFilter.value;
        const filtrados = lista.filter(pacote => {
            const matchStatus = !status || pacote.statusAtual === status;
            const matchTermo = !termo || `${pacote.codigoRastreio || ''} ${pacote.descricao || ''}`.toLowerCase().includes(termo);
            return matchStatus && matchTermo;
        });
        packageCount.textContent = `${filtrados.length} de ${lista.length} ${lista.length === 1 ? 'pacote' : 'pacotes'}`;
        renderizarPacotes(filtrados, lista.length);
    }

    function renderizarPacotes(pacotes, total) {
        if (!pacotes || pacotes.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'empty-state';
            const title = document.createElement('strong');
            const detail = document.createElement('span');
            if (total === 0) {
                title.textContent = 'Nenhum pacote por aqui.';
                detail.textContent = 'Quando uma compra ou e-mail de envio entrar no sistema, ele aparecerá neste painel.';
            } else {
                title.textContent = 'Nenhum pacote encontrado.';
                detail.textContent = 'Ajuste a busca ou o filtro de status para ver outros pacotes.';
            }
            empty.append(title, detail);
            pacotesContainer.replaceChildren(empty);
            return;
        }
        pacotesContainer.replaceChildren();
        pacotes.forEach(pacote => {
            const card = document.createElement('div');
            card.className = `card ${classeStatus(pacote.statusAtual)}`;
            const head = document.createElement('div');
            head.className = 'card-head';
            const heading = document.createElement('div');
            const kicker = document.createElement('p');
            kicker.className = 'card-kicker';
            kicker.textContent = 'CÓDIGO DE RASTREIO';
            const title = document.createElement('h3');
            title.textContent = pacote.codigoRastreio || 'Sem código';
            const badge = document.createElement('div');
            badge.className = 'status-badge';
            badge.textContent = pacote.statusAtual || 'Desconhecido';
            heading.append(kicker, title);
            head.append(heading, badge);
            const description = document.createElement('p');
            description.className = 'description';
            description.textContent = pacote.descricao || 'Compra sem descrição';
            const timeline = document.createElement('div');
            timeline.className = 'timeline';
            let historico = [];
            try {
                if (pacote.historicoBruto) {
                    historico = typeof pacote.historicoBruto === 'string' ? JSON.parse(pacote.historicoBruto) : pacote.historicoBruto;
                }
            } catch (error) {
                console.error(`Erro ao ler o histórico do pacote ${pacote.codigoRastreio}`, error);
            }
            if (!Array.isArray(historico)) historico = [];

            if (historico.length === 0) {
                const empty = document.createElement('p');
                empty.className = 'muted';
                empty.textContent = 'Aguardando movimentação na transportadora...';
                timeline.appendChild(empty);
            } else {
                [...historico].reverse().forEach(evento => {
                    const event = document.createElement('div');
                    event.className = 'evento';
                    const date = document.createElement('div');
                    date.className = 'evento-data';
                    date.textContent = formatDateTime(evento.data);
                    const status = document.createElement('div');
                    status.className = 'evento-status';
                    status.textContent = evento.status || 'Desconhecido';
                    const local = document.createElement('div');
                    local.className = 'evento-local';
                    local.textContent = evento.local || 'Não informado';
                    event.append(date, status, local);
                    timeline.appendChild(event);
                });
            }
            card.append(head, description, timeline);
            pacotesContainer.appendChild(card);
        });
    }

    function renderizarComprasFiltradas() {
        const termo = purchaseSearch.value.trim().toLowerCase();
        const filtradas = lastPurchases.filter(compra => {
            if (!termo) return true;
            return `${compra.loja || ''} ${compra.identificadorExterno || ''} ${compra.status || ''}`.toLowerCase().includes(termo);
        });
        purchaseCount.textContent = `${filtradas.length} de ${lastPurchases.length} ${lastPurchases.length === 1 ? 'pedido' : 'pedidos'}`;
        renderizarCompras(filtradas, lastPurchases.length);
    }

    function renderizarCompras(compras, total) {
        comprasContainer.replaceChildren();
        if (compras.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'empty-state';
            const title = document.createElement('strong');
            const detail = document.createElement('span');
            if (total === 0) {
                title.textContent = 'Nenhuma compra importada ainda.';
                detail.textContent = 'Quando o worker ler um e-mail de pedido, ele aparecerá aqui. Você também pode adicionar uma compra manualmente.';
            } else {
                title.textContent = 'Nenhuma compra encontrada.';
                detail.textContent = 'Tente outro termo de busca.';
            }
            empty.append(title, detail);
            comprasContainer.appendChild(empty);
            return;
        }
        compras.forEach(compra => {
            const card = document.createElement('article');
            card.className = 'purchase-card';
            const header = document.createElement('div');
            header.className = 'purchase-header';
            const store = document.createElement('strong');
            store.textContent = compra.loja || 'Loja não identificada';
            const status = document.createElement('span');
            status.className = 'purchase-status';
            status.textContent = compra.status || 'Importada';
            header.append(store, status);
            const id = document.createElement('small');
            id.textContent = compra.identificadorExterno ? `Pedido ${compra.identificadorExterno}` : 'Pedido importado';
            const meta = document.createElement('small');
            const partes = [];
            if (compra.dataCompra) partes.push(formatDate(compra.dataCompra));
            if (compra.total !== null && compra.total !== undefined) partes.push(formatMoney(compra.total, compra.moeda));
            meta.textContent = partes.length ? partes.join(' · ') : 'Sem data ou valor informado';

            const details = document.createElement('div');
            details.className = 'purchase-details hidden';
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'details-button';
            button.textContent = 'Ver detalhes';
            button.addEventListener('click', () => togglePurchaseDetails(compra, details, button));

            card.append(header, id, meta, button, details);
            comprasContainer.appendChild(card);

            if (expandedPurchases.has(compra.id)) {
                button.textContent = 'Ocultar detalhes';
                details.classList.remove('hidden');
                carregarDetalhesCompra(compra, details);
            }
        });
    }

    async function togglePurchaseDetails(compra, details, button) {
        if (expandedPurchases.has(compra.id)) {
            expandedPurchases.delete(compra.id);
            details.classList.add('hidden');
            button.textContent = 'Ver detalhes';
            return;
        }
        expandedPurchases.add(compra.id);
        details.classList.remove('hidden');
        button.textContent = 'Ocultar detalhes';
        await carregarDetalhesCompra(compra, details);
    }

    async function carregarDetalhesCompra(compra, details) {
        if (!detailCache.has(compra.id)) {
            details.textContent = 'Carregando detalhes...';
            try {
                detailCache.set(compra.id, await apiFetch(`/api/compras/${compra.id}`));
            } catch (error) {
                if (error.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
                details.textContent = error.message;
                return;
            }
        }
        renderizarDetalhesCompra(details, detailCache.get(compra.id));
    }

    function renderizarDetalhesCompra(container, detalhe) {
        container.replaceChildren();
        const itens = Array.isArray(detalhe.itens) ? detalhe.itens : [];
        const pacotes = Array.isArray(detalhe.pacotes) ? detalhe.pacotes : [];

        const itemsTitle = document.createElement('strong');
        itemsTitle.textContent = `Itens (${itens.length})`;
        container.appendChild(itemsTitle);
        if (itens.length === 0) {
            const empty = document.createElement('span');
            empty.className = 'muted';
            empty.textContent = 'Nenhum item detalhado neste pedido.';
            container.appendChild(empty);
        } else {
            const list = document.createElement('ul');
            list.className = 'detail-list';
            itens.forEach(item => {
                const li = document.createElement('li');
                const preco = item.precoUnitario !== null && item.precoUnitario !== undefined
                    ? ` — ${formatMoney(item.precoUnitario, detalhe.moeda)}`
                    : '';
                li.textContent = `${item.quantidade}x ${item.nome}${preco}`;
                list.appendChild(li);
            });
            container.appendChild(list);
        }

        const packagesTitle = document.createElement('strong');
        packagesTitle.className = 'detail-subtitle';
        packagesTitle.textContent = `Pacotes (${pacotes.length})`;
        container.appendChild(packagesTitle);
        if (pacotes.length === 0) {
            const empty = document.createElement('span');
            empty.className = 'muted';
            empty.textContent = 'Nenhum pacote vinculado a este pedido.';
            container.appendChild(empty);
        } else {
            const list = document.createElement('ul');
            list.className = 'detail-list';
            pacotes.forEach(pacote => {
                const li = document.createElement('li');
                li.textContent = `${pacote.codigoRastreio || 'Sem código'} · ${pacote.statusAtual || 'Sem status'}`;
                list.appendChild(li);
            });
            container.appendChild(list);
        }
    }

    function renderizarSyncStatus(sync) {
        syncPanel.replaceChildren();
        const heading = document.createElement('strong');
        heading.textContent = 'Leitura de e-mails (Gmail)';
        const detail = document.createElement('span');
        detail.className = 'sync-detail';
        const badge = document.createElement('span');

        if (!sync || !sync.ultimoStatus || sync.ultimoStatus === 'Nunca') {
            badge.className = 'sync-badge waiting';
            badge.textContent = 'Nunca sincronizado';
            detail.textContent = 'Nenhuma leitura do Gmail registrada ainda. Configure as credenciais OAuth e execute a autenticação do scraper para importar pedidos.';
        } else {
            const ok = sync.ultimoStatus === 'Sucesso';
            badge.className = `sync-badge ${ok ? 'ok' : 'fail'}`;
            badge.textContent = ok ? 'Última leitura OK' : 'Última leitura com erro';
            const partes = [];
            partes.push(`Última execução: ${formatDateTime(sync.ultimaExecucaoEm)}`);
            if (sync.ultimaSincronizacaoBemSucedidaEm) partes.push(`Último sucesso: ${formatDateTime(sync.ultimaSincronizacaoBemSucedidaEm)}`);
            partes.push(`${sync.ultimasMensagensEncontradas || 0} candidatas, ${sync.ultimosImportados || 0} importadas, ${sync.ultimosErros || 0} erros`);
            if (sync.ultimaMensagem) partes.push(sync.ultimaMensagem);
            detail.textContent = partes.join(' · ');
        }
        syncPanel.append(heading, badge, detail);
    }

    async function adicionarPacote(event) {
        event.preventDefault();
        const codigoRastreio = document.getElementById('manualTracking').value.trim();
        const descricao = document.getElementById('manualDescription').value.trim();
        if (codigoRastreio.length < 5 || !descricao) {
            showManualMessage('Informe um código de rastreio válido e uma descrição.', true);
            return;
        }
        try {
            await apiFetch('/api/pacotes', {
                method: 'POST',
                body: JSON.stringify({ codigoRastreio, descricao })
            });
            packageForm.reset();
            showManualMessage('Pacote adicionado.');
            await carregarDados(false);
        } catch (error) {
            if (error.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
            showManualMessage(error.message, true);
        }
    }

    async function adicionarCompra(event) {
        event.preventDefault();
        const loja = document.getElementById('purchaseStore').value.trim();
        if (!loja) {
            showManualMessage('Informe a loja da compra.', true);
            return;
        }
        const totalValue = document.getElementById('purchaseTotal').value;
        const dataValue = document.getElementById('purchaseDate').value;
        const payload = {
            loja,
            identificadorExterno: document.getElementById('purchaseOrderId').value.trim() || null,
            status: document.getElementById('purchaseStatus').value,
            total: totalValue === '' ? null : Number(totalValue),
            moeda: document.getElementById('purchaseCurrency').value,
            dataCompra: dataValue ? new Date(`${dataValue}T12:00:00`).toISOString() : null
        };
        try {
            await apiFetch('/api/compras', {
                method: 'POST',
                body: JSON.stringify(payload)
            });
            purchaseForm.reset();
            showManualMessage('Compra adicionada.');
            await carregarDados(false);
        } catch (error) {
            if (error.status === 401) { encerrarSessao('Sua sessão expirou. Entre novamente.', true); return; }
            showManualMessage(error.message, true);
        }
    }

    function showManualMessage(message, error = false) {
        manualMessage.textContent = message;
        manualMessage.className = `auth-message${error ? ' error' : ''}`;
    }

    function classeStatus(status) {
        if (status === 'Entregue') return 'delivered';
        if (status === 'Saiu para Entrega') return 'near-delivery';
        if (status === 'Em Trânsito' || status === 'Objeto Postado') return 'moving';
        return 'waiting';
    }

    function parseDate(value) {
        if (!value) return null;
        const date = new Date(value);
        return Number.isNaN(date.getTime()) ? null : date;
    }

    function formatDateTime(value) {
        const date = parseDate(value);
        return date ? date.toLocaleString('pt-BR') : '—';
    }

    function formatDate(value) {
        const date = parseDate(value);
        return date ? date.toLocaleDateString('pt-BR') : '—';
    }

    function formatMoney(value, moeda) {
        if (value === null || value === undefined || value === '') return '—';
        const number = Number(value);
        if (Number.isNaN(number)) return '—';
        try {
            return number.toLocaleString('pt-BR', { style: 'currency', currency: moeda || 'BRL' });
        } catch (error) {
            return `${moeda || 'BRL'} ${number.toFixed(2)}`;
        }
    }

    authForm.addEventListener('submit', event => {
        event.preventDefault();
        autenticar(authMode === 'register');
    });
    btnToggleMode.addEventListener('click', () => setAuthMode(authMode === 'login' ? 'register' : 'login'));
    btnAtualizar.addEventListener('click', () => carregarDados(true));
    btnLogout.addEventListener('click', () => encerrarSessao('Sessão encerrada.'));
    btnExportar.addEventListener('click', exportarDados);
    btnExcluir.addEventListener('click', excluirConta);
    packageSearch.addEventListener('input', renderizarPacotesFiltrados);
    packageStatusFilter.addEventListener('change', renderizarPacotesFiltrados);
    purchaseSearch.addEventListener('input', renderizarComprasFiltradas);
    packageForm.addEventListener('submit', adicionarPacote);
    purchaseForm.addEventListener('submit', adicionarCompra);

    async function iniciar() {
        setAuthMode('login');
        if (!token) return;
        try {
            const user = await apiFetch('/api/auth/me');
            setLoggedIn(user);
            await carregarDados(true);
        } catch (error) {
            encerrarSessao(
                error.status === 401 ? 'Sua sessão expirou. Entre novamente.' : 'Não foi possível restaurar sua sessão.',
                true
            );
        }
    }

    iniciar();
});
