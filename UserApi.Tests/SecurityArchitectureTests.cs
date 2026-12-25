using System.Reflection;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using UserApi.Controllers;
using UserApi.Core.DTOs.Fulfillment.Requests;
using UserApi.Core.Models.DTOs;
using UserApi.Configuration;
using UserApi.Helper;
using Microsoft.AspNetCore.SignalR;

namespace UserApi.Tests;

public sealed class SecurityArchitectureTests
{
    [Fact]
    public void LegacyProductMutationEndpoints_RequireCatalogManagePolicy()
    {
        var mutationMethods = typeof(ProductController)
            .GetMethods()
            .Where(method => method.Name is nameof(ProductController.Create) or nameof(ProductController.CreateByCode))
            .ToArray();

        Assert.Equal(2, mutationMethods.Length);
        Assert.All(mutationMethods, method =>
            Assert.Contains(
                method.GetCustomAttributes<AuthorizeAttribute>(),
                attribute => attribute.Policy == AuthorizationPolicies.CatalogManage));
    }

    [Fact]
    public async Task GenerateOtp_InProduction_DoesNotExposeOtpEvenWhenFeatureFlagIsEnabled()
    {
        var controller = new AuthManagementController(
            new FakeMediator("654321"),
            new FakeWebHostEnvironment(Environments.Production),
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:ExposeOtpInResponse"] = "true"
                })
                .Build());

        var result = await controller.GenerateOtp(new OtpRequestDto { PhoneNumber = "09120000000" });

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        using var document = System.Text.Json.JsonDocument.Parse(json);

        Assert.DoesNotContain("654321", json);
        Assert.False(document.RootElement.TryGetProperty("Otp", out _));
    }

    [Fact]
    public async Task GenerateOtp_InDevelopment_ExposesOtpOnlyWhenFeatureFlagIsEnabled()
    {
        var controller = new AuthManagementController(
            new FakeMediator("123456"),
            new FakeWebHostEnvironment(Environments.Development),
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:ExposeOtpInResponse"] = "true"
                })
                .Build());

        var result = await controller.GenerateOtp(new OtpRequestDto { PhoneNumber = "09120000000" });

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.Contains("123456", json);
    }

    [Fact]
    public void MockFulfillment_InProduction_ReturnsNotFound()
    {
        var controller = new MockFulfillmentController(new FakeWebHostEnvironment(Environments.Production));

        var result = controller.Token(new FulfillmentTokenRequestDto
        {
            Username = "icscore",
            Password = "secret"
        });

        Assert.IsType<NotFoundResult>(result);
    }

    [Theory]
    [InlineData(typeof(JobController), "Admin")]
    [InlineData(typeof(NotificationController), "Admin")]
    [InlineData(typeof(AdminFulfillmentController), "Admin,Operator")]
    public void SensitiveControllers_RequireExpectedRoles(Type controllerType, string expectedRoles)
    {
        var authorize = controllerType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Equal(expectedRoles, authorize!.Roles);
    }

    [Fact]
    public void JobBackgroundProcessor_IsNotExposedAsAnApiAction()
    {
        var processJob = typeof(JobController).GetMethod(nameof(JobController.ProcessJob));

        Assert.NotNull(processJob);
        Assert.NotNull(processJob!.GetCustomAttribute<NonActionAttribute>());
    }

    [Fact]
    public void NotificationHub_RequiresAuthenticationAndExposesNoClientInvokableOtpBroadcast()
    {
        Assert.NotNull(typeof(NotificationHub).GetCustomAttribute<AuthorizeAttribute>());
        var clientInvokableMethods = typeof(NotificationHub)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(method => method.DeclaringType != typeof(Hub))
            .ToArray();

        Assert.Empty(clientInvokableMethods);
    }

    [Fact]
    public void VerifyOtp_AcceptsOtpOnlyInRequestBody()
    {
        var method = typeof(AuthManagementController).GetMethod(nameof(AuthManagementController.VerifyOtp));

        Assert.NotNull(method);
        var parameters = method!.GetParameters();
        Assert.NotNull(parameters[0].GetCustomAttribute<FromBodyAttribute>());
        Assert.All(parameters, parameter => Assert.Null(parameter.GetCustomAttribute<FromQueryAttribute>()));
    }

    private sealed class FakeMediator(string otp) : IMediator
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            Task.FromResult((TResponse)(object)otp);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            Task.CompletedTask;

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            Task.FromResult<object?>(otp);

        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification =>
            Task.CompletedTask;

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default) =>
            EmptyAsync<TResponse>();

        public IAsyncEnumerable<object?> CreateStream(
            object request,
            CancellationToken cancellationToken = default) =>
            EmptyAsync<object?>();

        private static async IAsyncEnumerable<T> EmptyAsync<T>()
        {
            await Task.CompletedTask;
            yield break;
        }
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
