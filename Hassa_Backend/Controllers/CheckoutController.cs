using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class CheckoutController(ICheckoutService checkout, IFulfillmentService fulfillment) : ControllerBase
{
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
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await checkout.CheckoutAsync(request, cancellationToken);
            var response = BaseResponse<CheckoutResponse>.Success(
                result,
                "Checkout initiated. Complete the payment using the redirect URL.");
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
            var result = await fulfillment.ConfirmAndFulfillAsync(request.PaymentId, cancellationToken);
            var message = result.Fulfilled
                ? "Payment confirmed."
                : result.Error ?? "Payment confirmation is incomplete.";
            var response = BaseResponse<FulfillmentResponse>.Success(result, message);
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
