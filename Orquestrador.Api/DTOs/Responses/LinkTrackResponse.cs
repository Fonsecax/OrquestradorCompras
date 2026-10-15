using System.Text.Json.Serialization;

namespace Orquestrador.Api.DTOs.Responses
{
    public class LinkTrackResponse
    {
        [JsonPropertyName("codigo")]
        public string? Codigo { get; set; }

        [JsonPropertyName("eventos")]
        public List<LinkTrackEvento> Eventos { get; set; } = new();
    }

    public class LinkTrackEvento
    {
        [JsonPropertyName("data")]
        public string? Data { get; set; }

        [JsonPropertyName("hora")]
        public string? Hora { get; set; }

        [JsonPropertyName("local")]
        public string? Local { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }
    }
}