using Hassa_Backend.Controllers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Validators.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Hassa_Backend.Tests.Controllers;

public sealed class CheckoutControllerTests
{
    [Fact]
    public async Task Checkout_reports_completed_payment_when_saved_method_charge_is_paid()
    {
        var checkoutResult = new CheckoutResponse
        {
            Order = new OrderDTO(),
            PaymentId = Guid.NewGuid(),
            PaymentStatus = PaymentStatus.Paid,
            RedirectUrl = string.Empty
        };
        var controller = new CheckoutController(
            new StubCheckoutService(checkoutResult),
            new StubFulfillmentService(new FulfillmentResponse()));

        var action = await controller.Checkout(new CheckoutRequest(), default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        var response = Assert.IsType<BaseResponse<CheckoutResponse>>(objectResult.Value);
        Assert.Equal(StatusCodes.Status200OK, objectResult.StatusCode);
        Assert.Equal("Payment completed. Confirm the checkout to fulfill the order.", response.Message);
    }

    [Fact]
    public async Task Checkout_requests_redirect_only_when_pending_payment_has_a_redirect_url()
    {
        var checkoutResult = new CheckoutResponse
        {
            Order = new OrderDTO(),
            PaymentId = Guid.NewGuid(),
            PaymentStatus = PaymentStatus.Pending,
            RedirectUrl = "https://provider/payment"
        };
        var controller = new CheckoutController(
            new StubCheckoutService(checkoutResult),
            new StubFulfillmentService(new FulfillmentResponse()));

        var action = await controller.Checkout(new CheckoutRequest(), default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        var response = Assert.IsType<BaseResponse<CheckoutResponse>>(objectResult.Value);
        Assert.Equal("Checkout initiated. Complete the payment using the redirect URL.", response.Message);
    }

    [Fact]
    public async Task InstantCheckout_forwards_product_quantity_and_promo_code()
    {
        var checkoutResult = new CheckoutResponse
        {
            Order = new OrderDTO(),
            PaymentId = Guid.NewGuid(),
            PaymentStatus = PaymentStatus.Pending,
            RedirectUrl = "https://provider/payment"
        };
        var service = new StubCheckoutService(checkoutResult);
        var controller = new CheckoutController(
            service,
            new StubFulfillmentService(new FulfillmentResponse()));
        var request = new InstantCheckoutRequest
        {
            ProductId = Guid.NewGuid(),
            Quantity = 2,
            PromoCode = "INSTANT10"
        };

        var action = await controller.InstantCheckout(request, default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        var response = Assert.IsType<BaseResponse<CheckoutResponse>>(objectResult.Value);
        Assert.Equal(StatusCodes.Status200OK, objectResult.StatusCode);
        Assert.Same(request, service.InstantRequest);
        Assert.Same(checkoutResult, response.Data);
    }

    [Fact]
    public async Task InstantCheckout_validator_rejects_missing_product_and_invalid_quantity()
    {
        var validator = new InstantCheckoutRequestValidator();

        var result = await validator.ValidateAsync(new InstantCheckoutRequest
        {
            ProductId = Guid.Empty,
            Quantity = 0
        });

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(InstantCheckoutRequest.ProductId));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(InstantCheckoutRequest.Quantity));
    }

    [Fact]
    public async Task Confirm_returns_bad_gateway_when_a_card_failed()
    {
        var result = Result(CardIssuanceStatus.Failed, fulfilled: false);
        result.Error = "Some issued cards could not be decrypted.";
        var controller = new CheckoutController(new UnusedCheckoutService(), new StubFulfillmentService(result));

        var action = await controller.Confirm(new ConfirmPaymentRequest { PaymentId = Guid.NewGuid() }, default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        Assert.Equal(StatusCodes.Status502BadGateway, objectResult.StatusCode);
        var response = Assert.IsType<BaseResponse<FulfillmentResponse>>(objectResult.Value);
        Assert.False(response.IsSuccess);
        Assert.Same(result, response.Data);
        Assert.Equal(result.Error, response.Message);
    }

    [Fact]
    public async Task Confirm_returns_222_when_likecard_wallet_is_insufficient()
    {
        var result = new FulfillmentResponse
        {
            Order = new OrderDTO(),
            PaymentStatus = PaymentStatus.Paid,
            Fulfilled = false,
            Error = "The LikeCard wallet balance is insufficient. Top up the provider wallet, then confirm this checkout again.",
            ErrorCode = FulfillmentResponse.LikeCardInsufficientBalanceErrorCode,
            CanRetry = true
        };
        var controller = new CheckoutController(new UnusedCheckoutService(), new StubFulfillmentService(result));

        var action = await controller.Confirm(new ConfirmPaymentRequest { PaymentId = Guid.NewGuid() }, default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        Assert.Equal(222, objectResult.StatusCode);
        var response = Assert.IsType<BaseResponse<FulfillmentResponse>>(objectResult.Value);
        Assert.False(response.IsSuccess);
        Assert.Same(result, response.Data);
        Assert.Equal(FulfillmentResponse.LikeCardInsufficientBalanceErrorCode, response.Data!.ErrorCode);
        Assert.True(response.Data.CanRetry);
    }

    [Fact]
    public async Task Confirm_returns_accepted_when_card_issuance_is_pending()
    {
        var result = Result(CardIssuanceStatus.Pending, fulfilled: false);
        result.Error = "Some cards are still being issued. Try confirming again shortly.";
        var controller = new CheckoutController(new UnusedCheckoutService(), new StubFulfillmentService(result));

        var action = await controller.Confirm(new ConfirmPaymentRequest { PaymentId = Guid.NewGuid() }, default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        Assert.Equal(StatusCodes.Status202Accepted, objectResult.StatusCode);
        var response = Assert.IsType<BaseResponse<FulfillmentResponse>>(objectResult.Value);
        Assert.True(response.IsSuccess);
        Assert.Same(result, response.Data);
    }

    [Fact]
    public async Task Confirm_returns_ok_when_fulfillment_completed()
    {
        var result = Result(CardIssuanceStatus.Issued, fulfilled: true);
        var controller = new CheckoutController(new UnusedCheckoutService(), new StubFulfillmentService(result));

        var action = await controller.Confirm(new ConfirmPaymentRequest { PaymentId = Guid.NewGuid() }, default);

        var objectResult = Assert.IsType<ObjectResult>(action);
        Assert.Equal(StatusCodes.Status200OK, objectResult.StatusCode);
        var response = Assert.IsType<BaseResponse<FulfillmentResponse>>(objectResult.Value);
        Assert.True(response.IsSuccess);
        Assert.True(response.Data!.Fulfilled);
    }

    private static FulfillmentResponse Result(CardIssuanceStatus status, bool fulfilled) => new()
    {
        Order = new OrderDTO(),
        PaymentStatus = PaymentStatus.Paid,
        Fulfilled = fulfilled,
        Cards = [new IssuedCardDTO { Status = status }]
    };

    private sealed class StubFulfillmentService(FulfillmentResponse result) : IFulfillmentService
    {
        public Task<Hassa_Backend.Models.DTOs.Dashboard.DashboardOrderSerialsDTO?> RevealOrderSerialsForDashboardAsync(
            Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<FulfillmentResponse> ConfirmAndFulfillAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default) => Task.FromResult(result);

        public Task<IReadOnlyList<IssuedCardSummaryDTO>> GetCardsForOrderAsync(
            Guid orderId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IssuedCardDTO> RevealCardAsync(
            Guid orderId,
            Guid cardIssuanceId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class UnusedCheckoutService : ICheckoutService
    {
        public Task<DeliveryInformationResponse> SaveDeliveryInformationAsync(
            DeliveryInformationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CheckoutResponse> CheckoutAsync(
            CheckoutRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CheckoutResponse> InstantCheckoutAsync(
            InstantCheckoutRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<PromotionPreviewResponse> PreviewPromotionAsync(
            PromotionPreviewRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class StubCheckoutService(CheckoutResponse result) : ICheckoutService
    {
        public InstantCheckoutRequest? InstantRequest { get; private set; }

        public Task<CheckoutResponse> CheckoutAsync(
            CheckoutRequest request,
            CancellationToken cancellationToken = default) => Task.FromResult(result);

        public Task<CheckoutResponse> InstantCheckoutAsync(
            InstantCheckoutRequest request,
            CancellationToken cancellationToken = default)
        {
            InstantRequest = request;
            return Task.FromResult(result);
        }

        public Task<DeliveryInformationResponse> SaveDeliveryInformationAsync(
            DeliveryInformationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<PromotionPreviewResponse> PreviewPromotionAsync(
            PromotionPreviewRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
