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
            var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(claim, out var id)) return Unauthorized();
            return Ok(await _context.Usuarios.AsNoTracking().Where(u => u.Id == id)
                .Select(u => new { u.Id, u.Nome, u.Email, u.DataCriacao, u.Ativo }).ToListAsync());
        }

        [HttpPost]
        public IActionResult CreateUsuario() => StatusCode(501, "Cadastro pÃºblico desativado atÃ© implementar OAuth ou senha com hash.");
    }
}
