using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Orquestrador.Api.Controllers;
using Orquestrador.Api.Data;
using Orquestrador.Api.DTOs.Requests;
using Orquestrador.Api.Services;
using Xunit;

namespace Orquestrador.Api.Tests.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task RegisterThenLogin_ReturnsTokenAndUser()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);

        var register = await controller.Register(new RegisterRequest
        {
            Nome = "Pessoa Teste",
            Email = " Pessoa@Example.Test ",
            Password = "SenhaMuitoSegura123!"
        });
        Assert.IsType<ObjectResult>(register);
        var created = Assert.IsType<ObjectResult>(register);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);

        var login = await controller.Login(new LoginRequest
        {
            Email = "pessoa@example.test",
            Password = "SenhaMuitoSegura123!"
        });
        var ok = Assert.IsType<OkObjectResult>(login);
        var token = ok.Value!.GetType().GetProperty("Token")!.GetValue(ok.Value) as string;
        var user = ok.Value!.GetType().GetProperty("User")!.GetValue(ok.Value);

        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Equal("pessoa@example.test", user!.GetType().GetProperty("Email")!.GetValue(user));

        var stored = await context.Usuarios.SingleAsync();
        Assert.NotEqual("SenhaMuitoSegura123!", stored.PasswordHash);
        Assert.True(new PasswordService().Verify("SenhaMuitoSegura123!", stored.PasswordHash!));
    }

    [Fact]
    public async Task Register_AcceptsShortPasswordAndAllowsLogin()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);

        var register = await controller.Register(new RegisterRequest
        {
            Nome = "Pessoa Teste",
            Email = "curta@example.test",
            Password = "1234"
        });
        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(register).StatusCode);

        var login = await controller.Login(new LoginRequest { Email = "curta@example.test", Password = "1234" });
        Assert.IsType<OkObjectResult>(login);
    }

    [Fact]
    public async Task Login_RejectsWrongPasswordAndUnknownEmail()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);
        await controller.Register(new RegisterRequest
        {
            Nome = "Pessoa Teste",
            Email = "pessoa@example.test",
            Password = "SenhaMuitoSegura123!"
        });

        var wrongPassword = await controller.Login(new LoginRequest { Email = "pessoa@example.test", Password = "OutraSenhaSegura123!" });
        var unknownEmail = await controller.Login(new LoginRequest { Email = "ninguem@example.test", Password = "SenhaMuitoSegura123!" });

        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsType<ObjectResult>(wrongPassword).StatusCode);
        Assert.Equal(StatusCodes.Status401Unauthorized, Assert.IsType<ObjectResult>(unknownEmail).StatusCode);
    }

    [Fact]
    public async Task Register_RejectsDuplicateEmail()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);
        var request = new RegisterRequest { Nome = "Pessoa", Email = "pessoa@example.test", Password = "SenhaMuitoSegura123!" };

        await controller.Register(request);
        var duplicate = await controller.Register(request);

        Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ObjectResult>(duplicate).StatusCode);
        Assert.Equal(1, await context.Usuarios.CountAsync());
    }

    [Fact]
    public async Task Me_ReturnsAuthenticatedUser()
    {
        await using var context = CreateContext();
        var controller = CreateController(context);
        await controller.Register(new RegisterRequest
        {
            Nome = "Pessoa Teste",
            Email = "pessoa@example.test",
            Password = "SenhaMuitoSegura123!"
        });
        var stored = await context.Usuarios.SingleAsync();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, stored.Id.ToString())
                }, "test"))
            }
        };

        var result = await controller.Me(default);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal("pessoa@example.test", ok.Value!.GetType().GetProperty("Email")!.GetValue(ok.Value));
    }

    private static AuthController CreateController(AppDbContext context)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "uma-chave-de-teste-com-mais-de-32-caracteres-123",
                ["Jwt:Issuer"] = "OrquestradorAuth",
                ["Jwt:Audience"] = "OrquestradorApp"
            })
            .Build();
        return new AuthController(context, configuration, new PasswordService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
}
