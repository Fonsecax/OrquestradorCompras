using System.Security.Claims;
using Orquestrador.Api.DTOs.Responses;

namespace Orquestrador.Api.Services.Interfaces
{
    public interface IConsultorStatusService
    {
        Task<StatusConsultorResponse?> ObterResumoAsync(ClaimsPrincipal usuario);
    }
}