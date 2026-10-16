using System.ComponentModel.DataAnnotations;

namespace Orquestrador.Api.DTOs.Requests;

public sealed class RegisterRequest
{
    [Required, MaxLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(12), MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}
