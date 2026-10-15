using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Responses;

namespace Orquestrador.Api.Services
{
    public class RastreadorBackgroundService : BackgroundService
    {
        private readonly ILogger<RastreadorBackgroundService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public RastreadorBackgroundService(ILogger<RastreadorBackgroundService> logger, IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("ðŸš€ Motor de rastreio em background iniciado!");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await AtualizarStatusPacotesAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "âŒ Erro crÃ­tico no loop de rastreio.");
                }

                await Task.Delay(TimeSpan.FromHours(2), stoppingToken);
            }
        }

        private async Task AtualizarStatusPacotesAsync(CancellationToken stoppingToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var pacotes = await context.Pacotes
                .Where(p => p.StatusAtual != "Entregue" && p.StatusAtual != "Cancelado")
                .ToListAsync(stoppingToken);

            if (!pacotes.Any()) return;

            var httpClient = _httpClientFactory.CreateClient();
            var usuario = _configuration["LinkTrack:User"];
            var token = _configuration["LinkTrack:Token"];
            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("LinkTrack nÃ£o configurado; atualizaÃ§Ã£o de rastreio ignorada.");
                return;
            }

            foreach (var pacote in pacotes)
            {
                _logger.LogInformation($"ðŸ” Consultando pacote: {pacote.CodigoRastreio}");

                var url = $"https://api.linketrack.com/track/json?user={usuario}&token={token}&codigo={pacote.CodigoRastreio}";
                var response = await httpClient.GetAsync(url, stoppingToken);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync(stoppingToken);
                    var dadosRastreio = JsonSerializer.Deserialize<LinkTrackResponse>(content);

                    if (dadosRastreio?.Eventos != null && dadosRastreio.Eventos.Any())
                    {
                        var ultimoEvento = dadosRastreio.Eventos.First();
                        
                        pacote.StatusAtual = ultimoEvento.Status ?? "Status indisponÃ­vel";
                        pacote.HistoricoBruto = content;
                        pacote.DataAtualizacao = DateTime.UtcNow;
                        
                        _logger.LogInformation($"ðŸ“¦ Status atualizado: {ultimoEvento.Status}");
                    }
                }
                
                await Task.Delay(2000, stoppingToken);
            }

            await context.SaveChangesAsync(stoppingToken);
        }
    }
}
