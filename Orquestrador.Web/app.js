document.addEventListener('DOMContentLoaded', () => {
    const btnAtualizar = document.getElementById('btnAtualizar');
    const tokenInput = document.getElementById('tokenInput');
    const pacotesContainer = document.getElementById('pacotesContainer');
    const loading = document.getElementById('loading');

    btnAtualizar.addEventListener('click', async () => {
        const token = tokenInput.value.trim();

        if (!token) {
            alert('Por favor, cole o seu Token JWT no campo indicado.');
            return;
        }

        // Prepara a interface para o carregamento
        loading.classList.remove('hidden');
        pacotesContainer.innerHTML = '';
        btnAtualizar.disabled = true;
        btnAtualizar.innerText = 'Buscando...';

        try {
            // Requisição para a nossa API C# (agora rodando na porta 5190 via contêiner ou local)
            const response = await fetch('http://localhost:5190/api/pacotes', {
                method: 'GET',
                headers: {
                    'Authorization': `Bearer ${token}`,
                    'Content-Type': 'application/json'
                }
            });

            if (!response.ok) {
                throw new Error(`Falha na autenticação ou erro no servidor (Status: ${response.status})`);
            }

            const pacotes = await response.json();
            renderizarPacotes(pacotes);

        } catch (error) {
            console.error(error);
            alert(`Erro ao buscar dados: ${error.message}\n\nVerifique se o backend está rodando no Docker e se o CORS está devidamente liberado.`);
        } finally {
            // Restaura o estado original do botão e oculta o loading
            loading.classList.add('hidden');
            btnAtualizar.disabled = false;
            btnAtualizar.innerText = 'Atualizar Dados';
        }
    });

    function renderizarPacotes(pacotes) {
        if (!pacotes || pacotes.length === 0) {
            pacotesContainer.innerHTML = '<p style="color: #6b7280;">Nenhuma encomenda encontrada no banco de dados.</p>';
            return;
        }

pacotes.forEach(pacote => {
            // Cria o elemento do Card
            const card = document.createElement('div');
            card.className = 'card';

            // Verifica se está entregue para pintar a etiqueta de verde (usando a classe do CSS)
            const statusClass = pacote.statusAtual.toLowerCase() === 'entregue' ? 'entregue' : '';

            // Estrutura base do card
            let html = `
                <h3>${pacote.codigoRastreio}</h3>
                <div class="status-badge ${statusClass}">${pacote.statusAtual}</div>
                <div class="timeline">
            `;

            // Tratamento do JSON do Histórico Bruto
            let historico = []; // A VARIÁVEL TEM QUE NASCER AQUI FORA!
            
            try {
                if (pacote.historicoBruto) {
                    historico = typeof pacote.historicoBruto === 'string' 
                        ? JSON.parse(pacote.historicoBruto) 
                        : pacote.historicoBruto;
                }
            } catch (e) {
                console.error(`Erro ao ler o histórico do pacote ${pacote.codigoRastreio}`, e);
            }

            // Preenchimento da Timeline
            if (historico.length === 0) {
                html += `<p style="font-size: 0.875rem; color: #6b7280;">Aguardando movimentação na transportadora...</p>`;
            } else {
                // Inverte a ordem do array para o evento mais recente aparecer no topo
                historico.reverse().forEach(evento => {
                    const dataFormatada = new Date(evento.data).toLocaleString('pt-BR');
                    
                    html += `
                        <div class="evento">
                            <div class="evento-data">${dataFormatada}</div>
                            <div class="evento-status">${evento.status}</div>
                            <div class="evento-local">${evento.local}</div>
                        </div>
                    `;
                });
            }

            html += `</div>`; // Fechamento da div .timeline
            card.innerHTML = html;
            
            // Adiciona o card renderizado na tela
            pacotesContainer.appendChild(card);
        });
    }
});