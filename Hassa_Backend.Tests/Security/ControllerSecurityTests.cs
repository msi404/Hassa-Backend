using System.Reflection;
using Hassa_Backend.Controllers;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Core;
using Microsoft.AspNetCore.Authorization;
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
    public void GenericCrudActionsRequireDashboardPolicy(string methodName)
    {
        var method = typeof(CrudControllerBase<,,,>).GetMethods()
            .Single(candidate => candidate.Name == methodName);

        Assert.Contains(
            method.GetCustomAttributes<AuthorizeAttribute>(),
            attribute => attribute.Policy == AuthorizationPolicies.Dashboard);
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
        Assert.Contains(
            controller.GetCustomAttributes<AuthorizeAttribute>(),
            attribute => attribute.Policy == AuthorizationPolicies.Dashboard);

        var declaredActions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .ToArray();
        Assert.Equal(["GetAll", "GetById"], declaredActions.Order());
    }

    [Fact]
    public void AdministrativeOrderActionsRequireDashboardPolicy()
    {
        foreach (var name in new[] { "GetAll", "GetById", "Update" })
        {
            var method = typeof(OrdersController).GetMethod(name)!;
            Assert.Contains(
                method.GetCustomAttributes<AuthorizeAttribute>(),
                attribute => attribute.Policy == AuthorizationPolicies.Dashboard);
        }
    }

    [Fact]
    public void PublicDtosCannotModifyPaymentStateOrExposeGatewayPayloads()
    {
        Assert.Null(typeof(OrderUpdateDTO).GetProperty("PaymentStatus"));
        Assert.Null(typeof(PaymentDTO).GetProperty("GatewayResponse"));
        Assert.Null(typeof(PaymentUpdateDTO).GetProperty("GatewayResponse"));
    }
}
