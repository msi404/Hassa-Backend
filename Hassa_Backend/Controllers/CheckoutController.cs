using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class CheckoutController(ICheckoutService checkout, IFulfillmentService fulfillment) : ControllerBase
{
    private const int LikeCardInsufficientBalanceStatusCode = 222;

    [HttpPost("delivery-information")]
    public async Task<IActionResult> SaveDeliveryInformation(
        [FromBody] DeliveryInformationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await checkout.SaveDeliveryInformationAsync(request, cancellationToken);
            var response = BaseResponse<DeliveryInformationResponse>.Success(
                result,
                "Delivery information saved.");
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<DeliveryInformationResponse>.Fail(
                ex.Message,
                StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPost]
    [EnableRateLimiting("promotion")]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
        => await ExecuteCheckoutAsync(
            () => checkout.CheckoutAsync(request, cancellationToken));

    [HttpPost("instant")]
    [EnableRateLimiting("promotion")]
    public async Task<IActionResult> InstantCheckout(
        [FromBody] InstantCheckoutRequest request,
        CancellationToken cancellationToken)
        => await ExecuteCheckoutAsync(
            () => checkout.InstantCheckoutAsync(request, cancellationToken));

    private async Task<IActionResult> ExecuteCheckoutAsync(Func<Task<CheckoutResponse>> checkoutAction)
    {
        try
        {
            var result = await checkoutAction();
            var message = result.PaymentStatus switch
            {
                PaymentStatus.Pending when result.Provider == PaymentProvider.CashOnDelivery =>
                    "Cash order created. Confirm checkout to arrange delivery; pay the courier on arrival.",
                PaymentStatus.Paid => "Payment completed. Confirm the checkout to fulfill the order.",
                PaymentStatus.Pending when !string.IsNullOrWhiteSpace(result.RedirectUrl) =>
                    "Checkout initiated. Complete the payment using the redirect URL.",
                PaymentStatus.Pending => "Payment initiated and is awaiting confirmation.",
                _ => "Checkout could not be completed."
            };
            var response = BaseResponse<CheckoutResponse>.Success(
                result,
                message);
            return StatusCode(response.StateCode, response);
        }
        catch (PaymentInitiationException ex)
        {
            var response = new BaseResponse<PaymentProviderFailureDTO>
            {
                StateCode = StatusCodes.Status502BadGateway,
                IsSuccess = false,
                Message = ex.Message,
                Data = new PaymentProviderFailureDTO
                {
                    Provider = ex.Provider,
                    ReachedProvider = ex.ReachedProvider,
                    ProviderStatusCode = ex.ProviderStatusCode,
                    ProviderErrorCode = ex.ProviderErrorCode
                }
            };
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<CheckoutResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm([FromBody] ConfirmPaymentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await fulfillment.ConfirmAndFulfillAsync(request.PaymentId, request.Token, cancellationToken);
            BaseResponse<FulfillmentResponse> response;

            if (result.Fulfilled)
            {
                response = BaseResponse<FulfillmentResponse>.Success(result,
                    result.PaymentStatus == PaymentStatus.Pending
                        ? "Delivery arranged. Cash payment is due on delivery."
                        : "Payment confirmed.");
            }
            else if (result.ErrorCode == FulfillmentResponse.LikeCardInsufficientBalanceErrorCode)
            {
                response = new BaseResponse<FulfillmentResponse>
                {
                    StateCode = LikeCardInsufficientBalanceStatusCode,
                    IsSuccess = false,
                    Message = result.Error,
                    Data = result
                };
            }
            else if (result.Cards.Any(card => card.Status == CardIssuanceStatus.Failed)
                     || (result.PaymentStatus == PaymentStatus.Paid
                         && !result.Cards.Any(card => card.Status == CardIssuanceStatus.Pending)))
            {
                response = new BaseResponse<FulfillmentResponse>
                {
                    StateCode = StatusCodes.Status502BadGateway,
                    IsSuccess = false,
                    Message = result.Error ?? "Card issuance failed.",
                    Data = result
                };
            }
            else if (result.PaymentStatus == PaymentStatus.Pending
                     || result.Cards.Any(card => card.Status == CardIssuanceStatus.Pending))
            {
                response = BaseResponse<FulfillmentResponse>.Success(
                    result,
                    result.Error ?? "Payment or card issuance is still processing.",
                    StatusCodes.Status202Accepted);
            }
            else
            {
                response = new BaseResponse<FulfillmentResponse>
                {
                    StateCode = StatusCodes.Status409Conflict,
                    IsSuccess = false,
                    Message = result.Error ?? "Payment confirmation failed.",
                    Data = result
                };
            }

            return StatusCode(response.StateCode, response);
        }
        catch (Exception ex) when (ex is InvalidOperationException or LikeCardApiException)
        {
            var response = BaseResponse<FulfillmentResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
        catch (BoxyApiException ex)
        {
            var response = BaseResponse<FulfillmentResponse>.Fail(ex.Message, StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPost("promotion/preview")]
    [EnableRateLimiting("promotion")]
    public async Task<IActionResult> PreviewPromotion(
        [FromBody] PromotionPreviewRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await checkout.PreviewPromotionAsync(request, cancellationToken);
            var response = BaseResponse<PromotionPreviewResponse>.Success(result, "Promo code is valid.");
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<PromotionPreviewResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }
}
