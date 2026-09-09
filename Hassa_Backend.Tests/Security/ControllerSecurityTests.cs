using System.Reflection;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Controllers;
using Hassa_Backend.Models.DTOs.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Hassa_Backend.Tests.Security;

public sealed class ControllerSecurityTests
{
    [Theory]
    [InlineData("GetAll")]
    [InlineData("GetById")]
    [InlineData("Create")]
    [InlineData("Update")]
    [InlineData("Delete")]
    public void GenericCrudActionsUseGlobalDynamicAuthorization(string methodName)
    {
        var method = typeof(CrudControllerBase<,,,>).GetMethods()
            .Single(candidate => candidate.Name == methodName);

        AssertNoCompetingAuthorizationMetadata(method);
    }

    [Fact]
    public void PublicCrudBaseOnlyAllowsAnonymousReads()
    {
        var methods = typeof(PublicReadCrudControllerBase<,,,>).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.DeclaringType == typeof(PublicReadCrudControllerBase<,,,>))
            .ToList();

        Assert.All(methods, method => Assert.NotEmpty(method.GetCustomAttributes<AllowAnonymousAttribute>()));
        Assert.Equal(["GetAll", "GetById"], methods.Select(method => method.Name).Order().ToArray());
    }

    [Fact]
    public void PaymentDashboardIsReadOnlyAndUsesGlobalDynamicAuthorization()
    {
        var controller = typeof(PaymentsController);
        AssertNoCompetingAuthorizationMetadata(controller);

        var declaredActions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .ToArray();
        Assert.Equal(["GetAll", "GetById"], declaredActions.Order());
    }

    [Fact]
    public void AdministrativeOrderActionsUseGlobalDynamicAuthorization()
    {
        foreach (var name in new[] { "GetAll", "GetById", "Update" })
        {
            var method = typeof(OrdersController).GetMethod(name)!;
            AssertNoCompetingAuthorizationMetadata(method);
        }
    }

    [Theory]
    [InlineData(typeof(CardsController))]
    [InlineData(typeof(CatalogController))]
    [InlineData(typeof(ContextsController))]
    [InlineData(typeof(PaymentTransactionsController))]
    [InlineData(typeof(RolePermissionController))]
    [InlineData(typeof(UploadController))]
    public void ProtectedDashboardControllersUseGlobalDynamicAuthorization(Type controller)
        => AssertNoCompetingAuthorizationMetadata(controller);

    [Fact]
    public void ControllersDoNotMixNormalAndDynamicAuthorizationAttributes()
    {
        var controllerMembers = typeof(CartController).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Append<MemberInfo>(type));

        Assert.All(controllerMembers, AssertNoCompetingAuthorizationMetadata);
    }

    [Fact]
    public void PublicDtosCannotModifyPaymentStateOrExposeGatewayPayloads()
    {
        Assert.Null(typeof(OrderUpdateDTO).GetProperty("PaymentStatus"));
        Assert.Null(typeof(PaymentDTO).GetProperty("GatewayResponse"));
        Assert.Null(typeof(PaymentUpdateDTO).GetProperty("GatewayResponse"));
    }

    private static void AssertNoCompetingAuthorizationMetadata(MemberInfo member)
    {
        Assert.Empty(member.GetCustomAttributes<AuthorizeAttribute>());
        Assert.DoesNotContain(
            member.GetCustomAttributes<ServiceFilterAttribute>(),
            attribute => attribute.ServiceType == typeof(DynamicAuthActionFilter));
    }
}
