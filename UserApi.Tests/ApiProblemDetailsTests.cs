using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using UserApi.Core.Errors;
using UserApi.Middlewares;

namespace UserApi.Tests;

public sealed class ApiProblemDetailsTests
{
    [Fact]
    public void InvalidModelState_UsesStableProblemDetailsContract()
    {
        var http = new DefaultHttpContext();
        http.Request.Path = "/api/cards";
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("CardNumber", "Card number is required.");
        var actionContext = new ActionContext(
            http,
            new RouteData(),
            new ActionDescriptor(),
            modelState);

        var result = Assert.IsType<BadRequestObjectResult>(
            ApiValidationProblemFactory.Create(actionContext));
        var problem = Assert.IsType<ValidationProblemDetails>(result.Value);

        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.Equal(ApiValidationProblemFactory.ErrorCode, problem.Extensions["code"]);
        Assert.Equal("/api/cards", problem.Instance);
        Assert.Contains("cardNumber", problem.Errors.Keys);
        Assert.Contains("application/problem+json", result.ContentTypes);
    }

    [Fact]
    public async Task UnhandledProductionException_DoesNotExposeInternalDetail()
    {
        var http = new DefaultHttpContext();
        http.Request.Path = "/api/orders";
        http.Response.Body = new MemoryStream();
        var middleware = new ExceptionMiddleware(
            _ => throw new Exception("database-secret-detail"),
            NullLogger<ExceptionMiddleware>.Instance,
            new FakeWebHostEnvironment(Environments.Production));

        await middleware.InvokeAsync(http);

        http.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(http.Response.Body);
        var root = document.RootElement;

        Assert.Equal(StatusCodes.Status500InternalServerError, http.Response.StatusCode);
        Assert.Equal("application/problem+json", http.Response.ContentType);
        Assert.Equal("INTERNAL_SERVER_ERROR", root.GetProperty("code").GetString());
        Assert.False(root.TryGetProperty("detail", out _));
        Assert.DoesNotContain("database-secret-detail", root.GetRawText());
        Assert.True(root.TryGetProperty("traceId", out _));
    }

    private sealed class FakeWebHostEnvironment(string environmentName) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "UserApi.Tests";
        public string WebRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
