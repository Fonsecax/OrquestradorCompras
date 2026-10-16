document.addEventListener('DOMContentLoaded', () => {
    const API_BASE_URL = window.ORQUESTRADOR_API_URL || 'http://localhost:5190';
    const btnAtualizar = document.getElementById('btnAtualizar');
    const btnLogin = document.getElementById('btnLogin');
    const btnRegister = document.getElementById('btnRegister');
    const btnExportar = document.getElementById('btnExportar');
    const btnExcluir = document.getElementById('btnExcluir');
    const accountActions = document.getElementById('accountActions');
    const emailInput = document.getElementById('emailInput');
    const passwordInput = document.getElementById('passwordInput');
    const authMessage = document.getElementById('authMessage');
    const pacotesContainer = document.getElementById('pacotesContainer');
    const loading = document.getElementById('loading');
    const statsContainer = document.getElementById('statsContainer');
    const packageCount = document.getElementById('packageCount');
    const comprasContainer = document.getElementById('comprasContainer');
    const purchaseCount = document.getElementById('purchaseCount');
    const lastUpdate = document.getElementById('lastUpdate');
    const connectionDot = document.getElementById('connectionDot');
    const connectionLabel = document.getElementById('connectionLabel');
    let refreshTimer;
    let token = '';

    btnLogin.addEventListener('click', () => autenticar(false));
    btnRegister.addEventListener('click', () => autenticar(true));
    btnAtualizar.addEventListener('click', () => carregarDados(true));
    btnExportar.addEventListener('click', exportarDados);
    btnExcluir.addEventListener('click', excluirConta);

    async function autenticar(registrar) {
        const email = emailInput.value.trim();
        const password = passwordInput.value;
        if (!email || !password) { showAuthMessage('Informe e-mail e senha.', true); return; }
        setAuthBusy(true);
        try {
            const response = await fetch(`${API_BASE_URL}/api/auth/${registrar ? 'register' : 'login'}`, {
                method: 'POST', headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(registrar ? { nome: email.split('@')[0], email, password } : { email, password })
            });
            if (!response.ok) throw new Error(response.status === 409 ? 'Este e-mail já está cadastrado.' : 'Não foi possível autenticar.');
            if (registrar) {
                showAuthMessage('Conta criada. Entrando...');
                return autenticar(false);
            }
            const body = await response.json();
            token = body.token;
            emailInput.disabled = true; passwordInput.disabled = true;
            btnLogin.classList.add('hidden'); btnRegister.classList.add('hidden'); btnAtualizar.classList.remove('hidden');
            accountActions.classList.remove('hidden');
            showAuthMessage('Conectado com segurança.');
            await carregarDados(true);
        } catch (error) { showAuthMessage(error.message, true); }
        finally { setAuthBusy(false); }
    }

    async function exportarDados() {
        try {
            const response = await fetch(`${API_BASE_URL}/api/usuarios/me/export`, { headers: { 'Authorization': `Bearer ${token}` } });
            if (!response.ok) throw new Error('Não foi possível exportar seus dados.');
            const blob = await response.blob();
            const url = URL.createObjectURL(blob);
            const link = document.createElement('a'); link.href = url; link.download = 'orquestrador-meus-dados.json'; link.click();
            URL.revokeObjectURL(url); showAuthMessage('Exportação gerada.');
        } catch (error) { showAuthMessage(error.message, true); }
    }

    async function excluirConta() {
        if (!window.confirm('Excluir sua conta e todos os dados importados? Esta ação não pode ser desfeita.')) return;
        try {
            const response = await fetch(`${API_BASE_URL}/api/usuarios/me`, { method: 'DELETE', headers: { 'Authorization': `Bearer ${token}` } });
            if (!response.ok) throw new Error('Não foi possível excluir a conta.');
            token = ''; clearTimeout(refreshTimer); emailInput.disabled = false; passwordInput.disabled = false;
            btnLogin.classList.remove('hidden'); btnRegister.classList.remove('hidden'); btnAtualizar.classList.add('hidden'); accountActions.classList.add('hidden');
            statsContainer.replaceChildren(); pacotesContainer.replaceChildren(); comprasContainer.replaceChildren();
            showAuthMessage('Conta excluída.');
        } catch (error) { showAuthMessage(error.message, true); }
    }

    async function carregarDados(mostrarEstado) {
        if (!token) {
            showError('Entre ou crie sua conta para ver suas compras.');
            return;
        }

        if (mostrarEstado) loading.classList.remove('hidden');
        btnAtualizar.disabled = true;
        btnAtualizar.innerText = 'Carregando...';

        try {
            const [summaryResponse, purchasesResponse] = await Promise.all([
                fetch(`${API_BASE_URL}/api/pacotes/status-consultor`, { headers: { 'Authorization': `Bearer ${token}` } }),
                fetch(`${API_BASE_URL}/api/compras`, { headers: { 'Authorization': `Bearer ${token}` } })
            ]);
            if (summaryResponse.status === 401 || purchasesResponse.status === 401) { token = ''; throw new Error('Sua sessão expirou. Entre novamente.'); }
            if (!summaryResponse.ok || !purchasesResponse.ok) throw new Error('Não foi possível carregar seus dados.');
            renderizarResumo(await summaryResponse.json());
            renderizarCompras(await purchasesResponse.json());
            connectionDot.classList.add('online');
            connectionLabel.innerText = 'Atualização automática ativa';
            clearTimeout(refreshTimer);
            refreshTimer = setTimeout(() => carregarDados(false), 10000);
        } catch (error) {
            connectionDot.classList.remove('online');
            connectionLabel.innerText = 'Falha na conexão';
            showError(error.message);
        } finally {
            loading.classList.add('hidden');
            btnAtualizar.disabled = false;
            btnAtualizar.innerText = 'Atualizar';
        }
    }

    function setAuthBusy(busy) { btnLogin.disabled = busy; btnRegister.disabled = busy; }
    function showAuthMessage(message, error = false) { authMessage.textContent = message; authMessage.className = `auth-message${error ? ' error' : ''}`; }

    function showError(message) {
        statsContainer.replaceChildren();
        const notice = document.createElement('div');
        notice.className = 'notice error';
        notice.textContent = message;
        statsContainer.appendChild(notice);
    }

    function renderizarResumo(resumo) {
        const stats = [
            ['Total de pacotes', resumo.totalPacotes, 'em acompanhamento', 'total'],
            ['A caminho', resumo.emTransito, 'em trânsito', 'transit'],
            ['Chegando hoje', resumo.proximosDaEntrega, 'saiu para entrega', 'near'],
            ['Entregues', resumo.entregues, 'finalizados', 'done']
        ];
        statsContainer.replaceChildren(...stats.map(([label, value, detail, type]) => {
            const article = document.createElement('article'); article.className = `stat-card ${type}`;
            const span = document.createElement('span'); span.textContent = label;
            const strong = document.createElement('strong'); strong.textContent = value;
            const small = document.createElement('small'); small.textContent = detail;
            article.append(span, strong, small); return article;
        }));
        lastUpdate.innerText = `Última leitura: ${new Date(resumo.atualizadoEm).toLocaleTimeString('pt-BR')}`;
        packageCount.innerText = `${resumo.totalPacotes} ${resumo.totalPacotes === 1 ? 'pacote' : 'pacotes'}`;
        renderizarPacotes(resumo.pacotes);
    }

    function renderizarPacotes(pacotes) {
        if (!pacotes || pacotes.length === 0) {
            const empty = document.createElement('div'); empty.className = 'empty-state';
            const title = document.createElement('strong'); title.textContent = 'Nenhum pacote por aqui.';
            const detail = document.createElement('span'); detail.textContent = 'Quando uma compra entrar no sistema, ela aparecerá neste painel.';
            empty.append(title, detail); pacotesContainer.replaceChildren(empty);
            return;
        }
        pacotesContainer.replaceChildren();
        pacotes.forEach(pacote => {
            const card = document.createElement('div');
            card.className = `card ${classeStatus(pacote.statusAtual)}`;
            const head = document.createElement('div'); head.className = 'card-head';
            const heading = document.createElement('div');
            const kicker = document.createElement('p'); kicker.className = 'card-kicker'; kicker.textContent = 'CÓDIGO DE RASTREIO';
            const title = document.createElement('h3'); title.textContent = pacote.codigoRastreio || 'Sem código';
            const badge = document.createElement('div'); badge.className = 'status-badge'; badge.textContent = pacote.statusAtual || 'Desconhecido';
            heading.append(kicker, title); head.append(heading, badge);
            const description = document.createElement('p'); description.className = 'description'; description.textContent = pacote.descricao || 'Compra sem descrição';
            const timeline = document.createElement('div'); timeline.className = 'timeline';
            let historico = [];
            try {
                if (pacote.historicoBruto) historico = typeof pacote.historicoBruto === 'string' ? JSON.parse(pacote.historicoBruto) : pacote.historicoBruto;
            } catch (error) { console.error(`Erro ao ler o histórico do pacote ${pacote.codigoRastreio}`, error); }

            if (historico.length === 0) {
                const empty = document.createElement('p'); empty.className = 'muted'; empty.textContent = 'Aguardando movimentação na transportadora...'; timeline.appendChild(empty);
            } else {
                [...historico].reverse().forEach(evento => {
                    const event = document.createElement('div'); event.className = 'evento';
                    const date = document.createElement('div'); date.className = 'evento-data'; date.textContent = new Date(evento.data).toLocaleString('pt-BR');
                    const status = document.createElement('div'); status.className = 'evento-status'; status.textContent = evento.status || 'Desconhecido';
                    const local = document.createElement('div'); local.className = 'evento-local'; local.textContent = evento.local || 'Não informado';
                    event.append(date, status, local); timeline.appendChild(event);
                });
            }
            card.append(head, description, timeline);
            pacotesContainer.appendChild(card);
        });
    }

    function renderizarCompras(compras) {
        purchaseCount.textContent = `${compras.length} ${compras.length === 1 ? 'pedido' : 'pedidos'}`;
        comprasContainer.replaceChildren();
        if (compras.length === 0) {
            const empty = document.createElement('div'); empty.className = 'empty-state';
            const title = document.createElement('strong'); title.textContent = 'Nenhuma compra importada ainda.';
            const detail = document.createElement('span'); detail.textContent = 'Quando o worker ler um e-mail de pedido, ele aparecerá aqui.';
            empty.append(title, detail);
            comprasContainer.appendChild(empty); return;
        }
        compras.forEach(compra => {
            const card = document.createElement('article'); card.className = 'purchase-card';
            const store = document.createElement('strong'); store.textContent = compra.loja || 'Loja não identificada';
            const status = document.createElement('span'); status.className = 'purchase-status'; status.textContent = compra.status || 'Importada';
            const id = document.createElement('small'); id.textContent = compra.identificadorExterno ? `Pedido ${compra.identificadorExterno}` : 'Pedido importado';
            const date = document.createElement('small'); date.textContent = compra.dataCompra ? new Date(compra.dataCompra).toLocaleDateString('pt-BR') : 'Data não informada';
            card.append(store, status, id, date); comprasContainer.appendChild(card);
        });
    }

    function classeStatus(status) {
        if (status === 'Entregue') return 'delivered';
        if (status === 'Saiu para Entrega') return 'near-delivery';
        if (status === 'Em Trânsito' || status === 'Objeto Postado') return 'moving';
        return 'waiting';
    }

});
