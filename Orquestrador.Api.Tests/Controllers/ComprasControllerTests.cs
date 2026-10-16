using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orquestrador.Api.Controllers;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Responses;
using Orquestrador.Api.Models;
using Xunit;

namespace Orquestrador.Api.Tests.Controllers;

public sealed class ComprasControllerTests
{
    [Fact]
    public async Task Obter_ReturnsDetailsToOwner()
    {
        var ownerId = Guid.NewGuid();
        await using var context = CreateContext();
        var purchase = new Compra { UsuarioId = ownerId, Loja = "Shop", Status = "Importada" };
        purchase.Itens.Add(new ItemCompra { Nome = "Produto", Quantidade = 2 });
        purchase.Pacotes.Add(new Pacote { UsuarioId = ownerId, CodigoRastreio = "AA123456789BR" });
        context.Compras.Add(purchase);
        await context.SaveChangesAsync();

        var result = await CreateController(context, ownerId).Obter(purchase.Id, CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        var details = Assert.IsType<CompraDetalheResponse>(response.Value);
        Assert.Single(details.Itens);
        Assert.Single(details.Pacotes);
    }

    [Fact]
    public async Task Obter_HidesPurchaseFromAnotherUser()
    {
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        await using var context = CreateContext();
        var purchase = new Compra { UsuarioId = ownerId, Loja = "Private Shop", Status = "Importada" };
        context.Compras.Add(purchase);
        await context.SaveChangesAsync();

        var result = await CreateController(context, otherUserId).Obter(purchase.Id, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    private static ComprasController CreateController(AppDbContext context, Guid userId)
    {
        var controller = new ComprasController(context)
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
        return controller;
    }

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
}
