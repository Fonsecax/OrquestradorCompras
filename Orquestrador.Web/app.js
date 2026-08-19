document.addEventListener('DOMContentLoaded', () => {
    const btnAtualizar = document.getElementById('btnAtualizar');
    const tokenInput = document.getElementById('tokenInput');
    const pacotesContainer = document.getElementById('pacotesContainer');
    const loading = document.getElementById('loading');
    const statsContainer = document.getElementById('statsContainer');
    const packageCount = document.getElementById('packageCount');
    const lastUpdate = document.getElementById('lastUpdate');
    const connectionDot = document.getElementById('connectionDot');
    const connectionLabel = document.getElementById('connectionLabel');
    let refreshTimer;

    tokenInput.value = localStorage.getItem('orquestradorToken') || '';
    btnAtualizar.addEventListener('click', () => carregarDados(true));

    async function carregarDados(mostrarEstado) {
        const token = tokenInput.value.trim();
        if (!token) {
            showError('Cole seu token JWT para conectar.');
            return;
        }

        localStorage.setItem('orquestradorToken', token);
        if (mostrarEstado) loading.classList.remove('hidden');
        btnAtualizar.disabled = true;
        btnAtualizar.innerText = 'Carregando...';

        try {
            const response = await fetch('http://localhost:5190/api/pacotes/status-consultor', {
                headers: { 'Authorization': `Bearer ${token}` }
            });
            if (!response.ok) throw new Error(`Não foi possível carregar seus dados (${response.status}).`);
            renderizarResumo(await response.json());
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

    function showError(message) {
        statsContainer.innerHTML = `<div class="notice error">${message}</div>`;
    }

    function renderizarResumo(resumo) {
        const stats = [
            ['Total de pacotes', resumo.totalPacotes, 'em acompanhamento', 'total'],
            ['A caminho', resumo.emTransito, 'em trânsito', 'transit'],
            ['Chegando hoje', resumo.proximosDaEntrega, 'saiu para entrega', 'near'],
            ['Entregues', resumo.entregues, 'finalizados', 'done']
        ];
        statsContainer.innerHTML = stats.map(([label, value, detail, type]) => `<article class="stat-card ${type}"><span>${label}</span><strong>${value}</strong><small>${detail}</small></article>`).join('');
        lastUpdate.innerText = `Última leitura: ${new Date(resumo.atualizadoEm).toLocaleTimeString('pt-BR')}`;
        packageCount.innerText = `${resumo.totalPacotes} ${resumo.totalPacotes === 1 ? 'pacote' : 'pacotes'}`;
        renderizarPacotes(resumo.pacotes);
    }

    function renderizarPacotes(pacotes) {
        if (!pacotes || pacotes.length === 0) {
            pacotesContainer.innerHTML = '<div class="empty-state"><strong>Nenhum pacote por aqui.</strong><span>Quando uma compra entrar no sistema, ela aparecerá neste painel.</span></div>';
            return;
        }

        pacotesContainer.innerHTML = '';
        pacotes.forEach(pacote => {
            const card = document.createElement('div');
            card.className = `card ${classeStatus(pacote.statusAtual)}`;
            let html = `<div class="card-head"><div><p class="card-kicker">CÓDIGO DE RASTREIO</p><h3>${pacote.codigoRastreio}</h3></div><div class="status-badge">${pacote.statusAtual}</div></div><p class="description">${pacote.descricao || 'Compra sem descrição'}</p><div class="timeline">`;
            let historico = [];
            try {
                if (pacote.historicoBruto) historico = typeof pacote.historicoBruto === 'string' ? JSON.parse(pacote.historicoBruto) : pacote.historicoBruto;
            } catch (error) { console.error(`Erro ao ler o histórico do pacote ${pacote.codigoRastreio}`, error); }

            if (historico.length === 0) {
                html += '<p class="muted">Aguardando movimentação na transportadora...</p>';
            } else {
                [...historico].reverse().forEach(evento => {
                    html += `<div class="evento"><div class="evento-data">${new Date(evento.data).toLocaleString('pt-BR')}</div><div class="evento-status">${evento.status}</div><div class="evento-local">${evento.local}</div></div>`;
                });
            }
            card.innerHTML = `${html}</div>`;
            pacotesContainer.appendChild(card);
        });
    }

    function classeStatus(status) {
        if (status === 'Entregue') return 'delivered';
        if (status === 'Saiu para Entrega') return 'near-delivery';
        if (status === 'Em Trânsito' || status === 'Objeto Postado') return 'moving';
        return 'waiting';
    }

    if (tokenInput.value) carregarDados(false);
});
