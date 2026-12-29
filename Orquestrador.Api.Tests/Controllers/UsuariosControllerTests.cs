using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Orquestrador.Api.Controllers;
using Orquestrador.Api.Data;
using Orquestrador.Api.Models;
using Xunit;

namespace Orquestrador.Api.Tests.Controllers;

public sealed class UsuariosControllerTests
{
    [Fact]
    public async Task DeleteMinhaConta_RemovesAllOwnedData()
    {
        var userId = Guid.NewGuid();
        await using var context = CreateContext();
        var purchase = new Compra { UsuarioId = userId, Loja = "Shop", Status = "Importada" };
        purchase.Itens.Add(new ItemCompra { Nome = "Item", Quantidade = 1 });
        purchase.Pacotes.Add(new Pacote { UsuarioId = userId, CodigoRastreio = "AA123456789BR" });
        context.Usuarios.Add(new Usuario { Id = userId, Nome = "User", Email = "user@example.test" });
        context.Compras.Add(purchase);
        context.MensagensEmail.Add(new MensagemEmail { UsuarioId = userId, ExternalId = "email-1", Tipo = "Pedido" });
        context.StatusSincronizacao.Add(new StatusSincronizacao { UsuarioId = userId, UltimoStatus = "Sucesso" });
        await context.SaveChangesAsync();

        var result = await CreateController(context, userId).DeleteMinhaConta(CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Empty(context.Usuarios);
        Assert.Empty(context.Compras);
        Assert.Empty(context.ItensCompra);
        Assert.Empty(context.Pacotes);
        Assert.Empty(context.MensagensEmail);
        Assert.Empty(context.StatusSincronizacao);
    }

    private static UsuariosController CreateController(AppDbContext context, Guid userId)
    {
        return new UsuariosController(context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString())
                    }, "test"))
                }
            }
        };
    }

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options);
}
