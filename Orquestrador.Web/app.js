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

    btnAtualizar.addEventListener('click', () => carregarDados(true));

    async function carregarDados(mostrarEstado) {
        const token = tokenInput.value.trim();
        if (!token) {
            showError('Cole seu token JWT para conectar.');
            return;
        }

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
            pacotesContainer.innerHTML = '<div class="empty-state"><strong>Nenhum pacote por aqui.</strong><span>Quando uma compra entrar no sistema, ela aparecerá neste painel.</span></div>';
            return;
        }

        pacotesContainer.innerHTML = '';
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

    function classeStatus(status) {
        if (status === 'Entregue') return 'delivered';
        if (status === 'Saiu para Entrega') return 'near-delivery';
        if (status === 'Em Trânsito' || status === 'Objeto Postado') return 'moving';
        return 'waiting';
    }

});
