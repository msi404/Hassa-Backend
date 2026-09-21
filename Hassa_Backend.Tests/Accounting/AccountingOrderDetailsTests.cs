using System.Security.Claims;
using System.Text.Json;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Controllers;
using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Hassa_Backend.Tests.Accounting;

public sealed partial class AccountingServiceTests
{
    [Fact]
    public async Task Order_details_include_linked_records_and_stored_prices_without_exposing_secrets()
    {
        await using var db = Database();
        var user = new User
        {
            Id = Guid.NewGuid(), FullName = "Customer Name", Email = "customer@example.test",
            PhoneNumber = "+9647700000000", UserName = "customer",
            PasswordHash = "secret-password", SecurityStamp = "secret-stamp", FcmToken = "secret-fcm"
        };
        var province = new Province { Id = Guid.NewGuid(), Name = "Baghdad", Code = "BG" };
        var region = new Region { Id = Guid.NewGuid(), Name = "Region", Province = province, ProvinceId = province.Id };
        var address = new ClientAddress
        {
            Id = Guid.NewGuid(), UserId = user.Id, Region = region, RegionId = region.Id,
            AdressText = "Order address", IsDeleted = true
        };
        var brand = new Brand { Id = Guid.NewGuid(), Title = "Brand", IsDeleted = true };
        var platformType = new PlatformType { Id = Guid.NewGuid(), Name = "Games" };
        var root = new Platform { Id = Guid.NewGuid(), Name = "Root", PlatformTypeId = platformType.Id, PlatformType = platformType };
        var middle = new Platform { Id = Guid.NewGuid(), Name = "Middle", PlatformParant = root, PlatformParantId = root.Id };
        var leaf = new Platform { Id = Guid.NewGuid(), Name = "Leaf", PlatformParant = middle, PlatformParantId = middle.Id };
        var order = AddOrder(db, Utc(2), deleted: true);
        order.UserId = user.Id;
        order.Comments = "Staff comment";
        order.DeliveryAddressId = address.Id;
        var delivery = new Delivery { Id = Guid.NewGuid(), Provider = "Boxy", Status = DeliveryStatus.Delivered };
        order.DeliveryId = delivery.Id;
        var item = Assert.Single(order.OrderItems);
        item.BeinSubscriptionJson = "{\"secret\":\"secret-upstream\"}";
        item.AddProviderReservations(["secret-reservation"]);
        var product = new Product
        {
            Id = item.ProductId, Title = "Renamed product", Price = 999, Currency = "IQD",
            BrandId = brand.Id, Brand = brand, PlatformId = leaf.Id, Platform = leaf, IsDeleted = true
        };
        var oldItem = OrderItem.FromProduct(product, 1);
        oldItem.OrderId = order.Id;
        oldItem.IsDeleted = true;
        var subscription = new BeinConnectSubscription
        {
            Id = Guid.NewGuid(), OrderItemId = item.Id, UserId = user.Id,
            FirstName = "Customer", LastName = "Name", IsClaimed = true
        };
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, PaymentStatus = PaymentStatus.Paid, Amount = order.TotalAmount,
            GatewayResponse = "secret-gateway", RedirectUrl = "https://example.test/secret-redirect"
        };
        var failedPayment = new Payment { Id = Guid.NewGuid(), OrderId = order.Id, PaymentStatus = PaymentStatus.Failed };
        order.PaymentId = payment.Id;
        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(), OrderId = order.Id, CreatedAt = Utc(3), Status = PaymentTransactionStatus.Failed,
            RequestPayload = "secret-request", ResponsePayload = "secret-response"
        };
        var card = new CardIssuance
        {
            Id = Guid.NewGuid(), OrderId = order.Id, OrderItemId = item.Id, ProductId = product.Id,
            Status = CardIssuanceStatus.Issued, SerialCode = "secret-serial", EncryptedSerial = "secret-encrypted"
        };
        db.Users.Add(user);
        db.ClientAddresses.Add(address);
        db.Products.Add(product);
        db.OrderItems.Add(oldItem);
        db.Deliveries.Add(delivery);
        db.BeinConnectSubscriptions.Add(subscription);
        db.Payments.AddRange(payment, failedPayment,
            new Payment { Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), Amount = 999999 });
        db.PaymentTransactions.Add(transaction);
        db.Set<CardIssuance>().Add(card);
        db.Promotions.Add(new Promotion { Id = order.PromotionId!.Value, PromoCode = "SAVE", IsDeleted = true });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var detail = await Service(db).GetOrderDetailsAsync(order.Id);
        Assert.NotNull(detail);
        Assert.True(detail.IsDeleted);
        Assert.Equal(user.FullName, detail.Customer!.FullName);
        Assert.Equal(user.Email, detail.Customer.Email);
        Assert.Equal("Order address", detail.DeliveryAddress!.AddressText);
        Assert.True(detail.DeliveryAddress.IsDeleted);
        Assert.Equal("Baghdad", detail.DeliveryAddress.Province!.Name);
        Assert.Equal("Boxy", detail.Delivery!.Provider);
        Assert.Equal(2, detail.OrderItems.Count);
        Assert.Single(detail.OrderItems, x => x.IsDeleted);
        var line = Assert.Single(detail.OrderItems, x => x.Id == item.Id);
        Assert.Equal(100, line.UnitPrice);
        Assert.Equal(999, line.Product!.CurrentPrice);
        Assert.True(line.Product.IsDeleted);
        Assert.Equal("Brand", line.Product.Brand!.Name);
        Assert.Equal("Leaf", line.Product.Platform!.Name);
        Assert.Equal("Middle", line.Product.ParentPlatform!.Name);
        Assert.Equal("Games", line.Product.PlatformType!.Name);
        Assert.True(line.BeinConnectSubscription!.IsClaimed);
        Assert.Equal(card.Id, Assert.Single(line.Cards).Id);
        Assert.Equal(2, detail.Payments.Count);
        Assert.Equal(payment.Id, detail.Payment!.Id);
        Assert.Equal(2, detail.PaymentTransactions.Count);
        Assert.Equal(Utc(2), detail.PaidAtUtc);
        Assert.Equal("SAVE", detail.Promotion!.PromoCode);
        Assert.True(detail.Promotion.IsDeleted);
        Assert.Equal(205, detail.TotalAmount);
        Assert.Empty(db.ChangeTracker.Entries());
        var json = JsonSerializer.Serialize(detail, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("secret-", json);
        foreach (var field in new[] { "passwordHash", "securityStamp", "fcmToken", "gatewayResponse", "redirectUrl",
                     "requestPayload", "responsePayload", "serialCode", "encryptedSerial", "providerReservationIds", "beinSubscriptionJson" })
            Assert.DoesNotContain($"\"{field}\"", json);
    }

    [Fact]
    public async Task Missing_optional_relations_are_null_and_unknown_order_returns_404()
    {
        await using var db = Database();
        var order = new Order { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Status = OrderStatus.Draft };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        var service = Service(db);
        var detail = await service.GetOrderDetailsAsync(order.Id);
        Assert.NotNull(detail);
        Assert.Null(detail.Customer);
        Assert.Null(detail.PaidAtUtc);
        Assert.Null(detail.DeliveryAddress);
        Assert.Null(detail.Delivery);
        Assert.Null(detail.Payment);
        Assert.Null(detail.Offer);
        Assert.Null(detail.Promotion);
        Assert.Empty(detail.OrderItems);
        Assert.Empty(detail.Payments);
        Assert.Empty(detail.PaymentTransactions);
        var response = await new AccountingController(service).GetOrderDetails(Guid.NewGuid(), default);
        var result = Assert.IsType<NotFoundObjectResult>(response.Result);
        Assert.Equal(404, Assert.IsType<BaseResponse<DashboardOrderDetailsDTO>>(result.Value).StateCode);
    }

    [Fact]
    public async Task Offer_details_and_paid_list_customer_are_order_scoped()
    {
        await using var db = Database();
        var user = new User { Id = Guid.NewGuid(), FullName = "Buyer", PhoneNumber = "07700000000" };
        var order = AddOrder(db, Utc(2));
        order.UserId = user.Id;
        var offer = new Offer { Id = Guid.NewGuid(), Title = "Offer" };
        order.ApplyOffer(offer.Id, new Dictionary<Guid, decimal>());
        db.Users.AddRange(user, new User { Id = Guid.NewGuid(), FullName = "Unrelated customer" });
        db.Offers.Add(offer);
        db.OfferItems.Add(new OfferItem { Id = Guid.NewGuid(), OfferId = offer.Id, ProductId = order.OrderItems.Single().ProductId });
        await db.SaveChangesAsync();
        var service = Service(db);
        var detail = await service.GetOrderDetailsAsync(order.Id);
        Assert.Equal("Offer", detail!.Offer!.Title);
        Assert.Equal(order.OrderItems.Single().ProductId, Assert.Single(detail.Offer.ProductIds));
        Assert.Null(detail.Promotion);
        var page = await service.GetPaidOrdersAsync(new() { From = new(2026, 9, 1), To = new(2026, 9, 30) });
        var row = Assert.Single(page.Orders.Items);
        Assert.Equal(user.Id, row.UserId);
        Assert.Equal("Buyer", row.Customer!.FullName);
        Assert.Equal(user.PhoneNumber, row.Customer.PhoneNumber);
    }

    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, false, 403)]
    [InlineData(true, true, 200)]
    public async Task Order_details_require_their_own_permission(bool authenticated, bool canReadDetails, int expected)
    {
        await using var db = Database();
        var role = new ApplicationRole { Id = Guid.NewGuid(), Name = "Accountant" };
        var permission = new Permission
        {
            Id = Guid.NewGuid(), SubjectName = "Accounting", ActionName = canReadDetails ? "GetOrderDetails" : "GetPaidOrders",
            FullName = canReadDetails ? "accounting.getorderdetails" : "accounting.getpaidorders"
        };
        db.Roles.Add(role);
        db.Permissions.Add(permission);
        db.RolePermissions.Add(new RolePermission { Id = Guid.NewGuid(), Role = role, RoleId = role.Id, Permission = permission, PermissionId = permission.Id });
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext();
        if (authenticated) http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Accountant")], "test"));
        var action = new ControllerActionDescriptor { ControllerName = "Accounting", ActionName = "GetOrderDetails" };
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), action, new ModelStateDictionary()), []);
        await new DynamicAuthActionFilter(db).OnAuthorizationAsync(context);
        if (expected == 401) Assert.IsType<UnauthorizedResult>(context.Result);
        else if (expected == 403) Assert.IsType<ForbidResult>(context.Result);
        else Assert.Null(context.Result);
    }
}
