using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Orquestrador.Api.Controllers;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Xunit;

namespace Orquestrador.Api.Tests.Controllers;

public sealed class ImportacaoControllerTests
{
    [Fact]
    public async Task ImportarEmail_IsIdempotentForIntegrationKey()
    {
        var userId = Guid.NewGuid();
        await using var context = CreateContext();
        var controller = CreateController(context, "integration-secret", userId);
        var request = NewRequest("message-1");

        var first = Assert.IsType<OkObjectResult>(await controller.ImportarEmail(request, CancellationToken.None));
        var second = Assert.IsType<OkObjectResult>(await controller.ImportarEmail(request, CancellationToken.None));

        Assert.True((bool)first.Value!.GetType().GetProperty("Imported")!.GetValue(first.Value)!);
        Assert.False((bool)second.Value!.GetType().GetProperty("Imported")!.GetValue(second.Value)!);
        Assert.Equal(1, await context.MensagensEmail.CountAsync());
        Assert.Equal(1, await context.Compras.CountAsync());
        Assert.Equal(1, await context.Pacotes.CountAsync());
    }

    [Fact]
    public async Task ImportarEmail_RejectsInvalidIntegrationKey()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, "integration-secret", Guid.NewGuid(), "wrong-secret");

        var result = await controller.ImportarEmail(NewRequest("message-2"), CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.Empty(context.MensagensEmail);
    }

    [Fact]
    public async Task ImportarEmail_LinksDifferentMessagesToSameTrackedPurchase()
    {
        await using var context = CreateContext();
        var userId = Guid.NewGuid();
        var controller = CreateController(context, "integration-secret", userId);
        var firstRequest = NewRequest("message-3");
        var secondRequest = NewRequest("message-4");
        secondRequest.Tipo = "Entrega";

        await controller.ImportarEmail(firstRequest, CancellationToken.None);
        var result = Assert.IsType<OkObjectResult>(await controller.ImportarEmail(secondRequest, CancellationToken.None));

        Assert.True((bool)result.Value!.GetType().GetProperty("Imported")!.GetValue(result.Value)!);
        Assert.Equal(1, await context.Compras.CountAsync());
        Assert.Equal(2, await context.MensagensEmail.CountAsync());
        Assert.Equal(1, await context.Pacotes.CountAsync());
    }

    [Fact]
    public async Task RegistrarSyncStatus_PersistsStatusForIntegrationUser()
    {
        await using var context = CreateContext();
        var userId = Guid.NewGuid();
        var controller = CreateController(context, "integration-secret", userId);

        var result = await controller.RegistrarSyncStatus(new SyncStatusRequest
        {
            Sucesso = true,
            Mensagem = "Sincronização concluída",
            MensagensEncontradas = 3,
            Importados = 2,
            Erros = 0,
            ExecutadoEm = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc)
        }, CancellationToken.None);

        Assert.IsType<OkResult>(result);
        var status = await context.StatusSincronizacao.SingleAsync();
        Assert.Equal(userId, status.UsuarioId);
        Assert.Equal("Sucesso", status.UltimoStatus);
        Assert.Equal(3, status.UltimasMensagensEncontradas);
        Assert.Equal(2, status.UltimosImportados);
        Assert.NotNull(status.UltimaSincronizacaoBemSucedidaEm);
    }

    [Fact]
    public async Task RegistrarSyncStatus_RejectsInvalidIntegrationKey()
    {
        await using var context = CreateContext();
        var controller = CreateController(context, "integration-secret", Guid.NewGuid(), "wrong-secret");

        var result = await controller.RegistrarSyncStatus(new SyncStatusRequest { Sucesso = true }, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.Empty(context.StatusSincronizacao);
    }

    private static ImportacaoController CreateController(AppDbContext context, string configuredKey, Guid userId, string? requestKey = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EmailIngestion:Key"] = configuredKey,
                ["EmailIngestion:UserId"] = userId.ToString()
            })
            .Build();
        var controller = new ImportacaoController(context, configuration)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.HttpContext.Request.Headers["X-Email-Ingestion-Key"] = requestKey ?? configuredKey;
        return controller;
    }

    private static EmailImportRequest NewRequest(string externalId) => new()
    {
        ExternalId = externalId,
        Remetente = "orders@example.test",
        Assunto = "Pedido enviado",
        RecebidaEm = DateTime.UtcNow,
        CodigoRastreio = "AA123456789BR",
        Loja = "Test Shop",
        Tipo = "Envio"
    };

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options);
}
