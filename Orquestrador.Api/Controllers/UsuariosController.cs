using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Orquestrador.Api.Data;
using Orquestrador.Api.Models;
using Microsoft.AspNetCore.Authorization;

namespace Orquestrador.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UsuariosController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsuariosController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Usuario>>> GetUsuarios()
        {
            var id = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(id, out var usuarioId)) return Unauthorized();
            var usuario = await _context.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId).Select(u => new { u.Id, u.Nome, u.Email, u.DataCriacao, u.Ativo }).ToListAsync();
            return Ok(usuario);
        }

        [HttpPost]
        public IActionResult CreateUsuario() => StatusCode(StatusCodes.Status501NotImplemented,
            "Cadastro pÃºblico desativado atÃ© que a autenticaÃ§Ã£o com senha ou OAuth seja implementada.");
    }
}
