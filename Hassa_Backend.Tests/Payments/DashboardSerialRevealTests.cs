using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Controllers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Dashboard;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Accounting;
using Hassa_Backend.Services.Fulfillment;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Theory]
    [InlineData("protected", "redeemable-secret")]
    [InlineData("provider", "provider-encrypted-secret")]
    [InlineData("legacy", "legacy-secret")]
    [InlineData("fallback", "legacy-secret")]
    [InlineData("unreadable", null)]
    public async Task Dashboard_reveal_reads_existing_codes_without_persisting_plaintext_or_bypassing_customer_ownership(
        string storage, string? expected)
    {
        await using var fixture = CreateFixture();
        var order = NewQiCardVerificationOrder();
        var item = order.OrderItems.Single();
        item.SetQuantity(2);
        var card = CreateIssuance(Guid.NewGuid(), order, item, item.Product, 0);
        var secondCard = CreateIssuance(Guid.NewGuid(), order, item, item.Product, 1);
        secondCard.SerialCode = "second-secret";
        var protection = new EphemeralDataProtectionProvider();
        card.EncryptedSerial = storage switch
        {
            "protected" => "hassa-dp:v1:" + protection.CreateProtector("Hassa_Backend.CardIssuance.Serial.v1").Protect("redeemable-secret"),
            "provider" => "provider-encrypted-secret",
            "legacy" => "",
            _ => "hassa-dp:v1:corrupt"
        };
        card.SerialCode = storage is "legacy" or "fallback" ? "legacy-secret" : "";
        var originalEncrypted = card.EncryptedSerial;
        var originalPlaintext = card.SerialCode;
        fixture.Context.Orders.Add(order);
        fixture.Context.Set<CardIssuance>().AddRange(card, secondCard);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        ConfigureCurrentUser(Guid.NewGuid()); // Dashboard staff is not the buyer.
        var provider = new SuccessfulLikeCardService(1);
        var service = new FulfillmentService(fixture.UnitOfWork, new PaidPaymentGatewayService(Guid.Empty), provider,
            new UnusedCardsService(), new NoCartReservationService(), new NoDeliveryDispatchService(), protection,
            NullLogger<FulfillmentService>.Instance);

        var result = await service.RevealOrderSerialsForDashboardAsync(order.Id);

        Assert.Equal(2, result!.Serials.Count);
        var serial = Assert.Single(result.Serials, x => x.CardId == card.Id);
        Assert.Equal("second-secret", Assert.Single(result.Serials, x => x.CardId == secondCard.Id).SerialCode);
        Assert.Equal(card.Id, serial.CardId);
        Assert.Equal(item.Id, serial.OrderItemId);
        Assert.Equal(expected, serial.SerialCode);
        Assert.Equal(expected is null ? "SERIAL_UNAVAILABLE" : null, serial.ErrorCode);
        Assert.Equal(0, provider.CreateBulkOrderCalls);
        Assert.Empty(fixture.Context.ChangeTracker.Entries());
        var stored = await fixture.Context.Set<CardIssuance>().AsNoTracking().SingleAsync(x => x.Id == card.Id);
        Assert.Equal(originalEncrypted, stored.EncryptedSerial);
        Assert.Equal(originalPlaintext, stored.SerialCode);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RevealCardAsync(order.Id, card.Id));

        var detail = await new AccountingService(fixture.Context, TimeProvider.System).GetOrderDetailsAsync(order.Id);
        Assert.All(Assert.Single(detail!.OrderItems).Cards, x => Assert.True(x.HasSerialCode));
        var json = JsonSerializer.Serialize(detail);
        Assert.DoesNotContain("redeemable-secret", json);
        Assert.DoesNotContain("legacy-secret", json);
        Assert.DoesNotContain("provider-encrypted-secret", json);
        Assert.DoesNotContain("hassa-dp:v1:", json);
        Assert.DoesNotContain("second-secret", json);
    }

    [Fact]
    public async Task Dashboard_reveal_excludes_unissued_deleted_surplus_and_foreign_cards_and_handles_missing_orders()
    {
        await using var fixture = CreateFixture();
        var order = NewQiCardVerificationOrder();
        var item = order.OrderItems.Single();
        var other = NewQiCardVerificationOrder();
        fixture.Context.Orders.AddRange(order, other);
        foreach (var kind in new[] { "pending", "failed", "deleted", "surplus", "negative", "empty", "foreign", "deleted-item" })
        {
            var card = CreateIssuance(Guid.NewGuid(), order, item, item.Product, 0);
            card.SerialCode = "must-not-reveal";
            switch (kind)
            {
                case "pending": card.Status = CardIssuanceStatus.Pending; break;
                case "failed": card.Status = CardIssuanceStatus.Failed; break;
                case "deleted": card.IsDeleted = true; break;
                case "surplus": card.UnitIndex = item.Quantity; break;
                case "negative": card.UnitIndex = -1; break;
                case "empty": card.SerialCode = " "; break;
                case "foreign":
                    card.OrderItem = other.OrderItems.Single();
                    card.OrderItemId = card.OrderItem.Id;
                    break;
                case "deleted-item":
                    var deleted = OrderItem.FromProduct(item.Product, 1);
                    deleted.Product = item.Product;
                    deleted.OrderId = order.Id;
                    deleted.IsDeleted = true;
                    fixture.Context.OrderItems.Add(deleted);
                    card.OrderItem = deleted;
                    card.OrderItemId = deleted.Id;
                    break;
            }
            fixture.Context.Set<CardIssuance>().Add(card);
        }
        await fixture.Context.SaveChangesAsync();
        var service = new FulfillmentService(fixture.UnitOfWork, new PaidPaymentGatewayService(Guid.Empty),
            new UnusedLikeCardService(), new UnusedCardsService(), new NoCartReservationService(),
            new NoDeliveryDispatchService(), new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);
        Assert.Empty((await service.RevealOrderSerialsForDashboardAsync(order.Id))!.Serials);
        Assert.Null(await service.RevealOrderSerialsForDashboardAsync(Guid.NewGuid()));

        var controller = new DashboardController(null!);
        var empty = await controller.RevealOrderSerials(order.Id, service, CancellationToken.None);
        Assert.IsType<OkObjectResult>(empty.Result);
        order.IsDeleted = true;
        await fixture.Context.SaveChangesAsync();
        var missing = await controller.RevealOrderSerials(order.Id, service, CancellationToken.None);
        var response = Assert.IsType<NotFoundObjectResult>(missing.Result);
        Assert.False(Assert.IsType<BaseResponse<DashboardOrderSerialsDTO>>(response.Value).IsSuccess);
    }

    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, false, 403)]
    [InlineData(true, true, 200)]
    public async Task Dashboard_reveal_requires_its_own_permission(bool authenticated, bool canReveal, int expected)
    {
        await using var fixture = CreateFixture();
        var role = new ApplicationRole { Id = Guid.NewGuid(), Name = "DashboardStaff" };
        var permission = new Permission
        {
            Id = Guid.NewGuid(), SubjectName = "Dashboard", ActionName = canReveal ? "RevealOrderSerials" : "GetSummary",
            FullName = canReveal ? "dashboard.revealorderserials" : "dashboard.getsummary"
        };
        fixture.Context.Roles.Add(role);
        fixture.Context.Permissions.Add(permission);
        fixture.Context.RolePermissions.Add(new RolePermission
        {
            Id = Guid.NewGuid(), Role = role, RoleId = role.Id, Permission = permission, PermissionId = permission.Id
        });
        await fixture.Context.SaveChangesAsync();
        var http = new DefaultHttpContext();
        if (authenticated)
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role.Name)], "test"));
        var action = new ControllerActionDescriptor { ControllerName = "Dashboard", ActionName = "RevealOrderSerials" };
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), action, new ModelStateDictionary()), []);
        await new DynamicAuthActionFilter(fixture.Context).OnAuthorizationAsync(context);
        if (expected == 401) Assert.IsType<UnauthorizedResult>(context.Result);
        else if (expected == 403) Assert.IsType<ForbidResult>(context.Result);
        else Assert.Null(context.Result);
        var controller = typeof(DashboardController);
        Assert.Equal(typeof(DynamicAuthActionFilter), controller.GetCustomAttribute<ServiceFilterAttribute>()!.ServiceType);
        Assert.Equal(new[] { "dashboard" }, controller.GetCustomAttribute<SwaggerGroupAttribute>()!.GroupNames);
        Assert.True(controller.GetMethod("RevealOrderSerials")!.GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);
    }
}
