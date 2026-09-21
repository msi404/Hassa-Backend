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
    public void GenericCrudActionsRequireDynamicPermission(string methodName)
    {
        var method = typeof(CrudControllerBase<,,,>).GetMethods()
            .Single(candidate => candidate.Name == methodName);

        AssertDynamicAuth(method);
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
    public void PaymentDashboardIsReadOnlyAndProtected()
    {
        var controller = typeof(PaymentsController);
        AssertDynamicAuth(controller);

        var declaredActions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .ToArray();
        Assert.Equal(["GetAll", "GetById"], declaredActions.Order());
    }

    [Fact]
    public void AdministrativeOrderActionsRequireDynamicPermission()
    {
        foreach (var name in new[] { "GetAll", "GetById", "Update" })
        {
            var method = typeof(OrdersController).GetMethod(name)!;
            AssertDynamicAuth(method);
        }
    }

    [Theory]
    [InlineData(typeof(CardsController))]
    [InlineData(typeof(AccountingController))]
    [InlineData(typeof(CashPaymentsController))]
    [InlineData(typeof(CatalogController))]
    [InlineData(typeof(ContextsController))]
    [InlineData(typeof(PaymentTransactionsController))]
    [InlineData(typeof(RolePermissionController))]
    [InlineData(typeof(UploadController))]
    [InlineData(typeof(UsersController))]
    public void ProtectedDashboardControllersRequireDynamicPermission(Type controller)
        => AssertDynamicAuth(controller);

    [Fact]
    public void PublicDtosCannotModifyPaymentStateOrExposeGatewayPayloads()
    {
        Assert.Null(typeof(OrderUpdateDTO).GetProperty("PaymentStatus"));
        Assert.Null(typeof(PaymentDTO).GetProperty("GatewayResponse"));
        Assert.Null(typeof(PaymentUpdateDTO).GetProperty("GatewayResponse"));
    }

    [Fact]
    public void AccountingActionsAreReadOnlyAndDashboardOnly()
    {
        var controller = typeof(AccountingController);
        Assert.Equal(["dashboard"], controller.GetCustomAttribute<SwaggerGroupAttribute>()!.GroupNames);
        Assert.Empty(controller.GetCustomAttributes<AllowAnonymousAttribute>());
        var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(5, actions.Length);
        Assert.All(actions, action =>
        {
            Assert.NotNull(action.GetCustomAttribute<HttpGetAttribute>());
            Assert.Empty(action.GetCustomAttributes<AllowAnonymousAttribute>());
            Assert.Null(action.GetCustomAttribute<SwaggerGroupAttribute>());
        });
    }

    private static void AssertDynamicAuth(MemberInfo member)
    {
        Assert.NotEmpty(member.GetCustomAttributes<AuthorizeAttribute>());
        Assert.Contains(
            member.GetCustomAttributes<ServiceFilterAttribute>(),
            attribute => attribute.ServiceType == typeof(DynamicAuthActionFilter));
    }
}
