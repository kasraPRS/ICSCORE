using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using UserApi.Controllers;

namespace UserApi.Tests;

public sealed class RetiredDeviceRoutesTests
{
    [Fact]
    public void ControllerRouting_ExposesFleetMissionsWithoutDeviceEndpoints()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers().AddApplicationPart(typeof(AdminFleetController).Assembly);
        using var provider = services.BuildServiceProvider();
        var actions = provider.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>().ToArray();
        var routes = actions.Select(action => action.AttributeRouteInfo?.Template?.TrimStart('/'))
            .OfType<string>()
            .ToArray();

        Assert.Contains("api/admin/fleet/missions", routes);
        Assert.All(actions.Where(action => IsUnder(action.AttributeRouteInfo?.Template ?? "", "api/admin/fleet/missions")),
            action => Assert.Contains(action.EndpointMetadata.OfType<IAuthorizeData>(), policy => policy.Roles == "Admin"));
        Assert.DoesNotContain(routes, route => IsUnder(route, "api/admin/fleet/kivo"));
        Assert.DoesNotContain(routes, route => IsUnder(route, "api/kivo"));
        Assert.DoesNotContain(routes, route => IsUnder(route, "api/v1/devices"));
    }

    private static bool IsUnder(string route, string prefix) =>
        route.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
        route.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
}
