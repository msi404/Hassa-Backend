using Hassa_Backend.ActionFilters;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Services.LikeCard;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

// Lets the dashboard browse each provider's catalog to pick what to create a local Product from.
// This is read-only passthrough to Nojoom/LikeCard - it does not touch our own Products table.
[Route("api/catalog")]
[ApiController]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class CatalogController(ICatalogProviderFactory catalogProviderFactory, ILikeCardService likeCardService) : ControllerBase
{
    // GET /api/catalog/Nojoom/products                       - everything Nojoom exposes (no categories)
    // GET /api/catalog/LikeCard/products                      - every LikeCard product, across every leaf
    //                                                            category (slow on a cold cache - see
    //                                                            LikeCardService.GetAllProductsAsync)
    // GET /api/catalog/LikeCard/products?categoryId=123        - just that LikeCard category
    [HttpGet("{source}/products")]
    public async Task<IActionResult> GetProducts(ProductSource source, [FromQuery] int? categoryId, CancellationToken cancellationToken)
    {
        try
        {
            var provider = catalogProviderFactory.Resolve(source);
            var products = await provider.ListProductsAsync(categoryId, cancellationToken);
            var response = BaseResponse<object>.Success(products);
            return StatusCode(response.StateCode, response);
        }
        catch (CardsApiException ex)
        {
            return CatalogFailure(NojoomFailureMessage(ex));
        }
        catch (LikeCardApiException ex)
        {
            return CatalogFailure(LikeCardFailureMessage(ex));
        }
    }

    // GET /api/catalog/likecard/categories - full nested tree (root categories with Children).
    // LikeCard only; Nojoom has no category concept.
    [HttpGet("likecard/categories")]
    public async Task<IActionResult> GetLikeCardCategories(CancellationToken cancellationToken)
    {
        try
        {
            var categories = await likeCardService.GetCategoriesAsync(cancellationToken);
            var response = BaseResponse<object>.Success(categories);
            return StatusCode(response.StateCode, response);
        }
        catch (LikeCardApiException ex)
        {
            return CatalogFailure(LikeCardFailureMessage(ex));
        }
    }

    // GET /api/catalog/likecard/categories/leaf - flattened list of just the leaf categories
    // (the ones you can actually pass as ?categoryId= to /products), for a simple dropdown.
    [HttpGet("likecard/categories/leaf")]
    public async Task<IActionResult> GetLikeCardLeafCategories(CancellationToken cancellationToken)
    {
        try
        {
            var categories = await likeCardService.GetCategoriesAsync(cancellationToken);
            var leaves = new List<LikeCardCategory>();
            CollectLeaves(categories, leaves);

            var response = BaseResponse<object>.Success(leaves);
            return StatusCode(response.StateCode, response);
        }
        catch (LikeCardApiException ex)
        {
            return CatalogFailure(LikeCardFailureMessage(ex));
        }
    }

    private static void CollectLeaves(List<LikeCardCategory> categories, List<LikeCardCategory> leaves)
    {
        foreach (var category in categories)
        {
            if (category.IsLeaf)
                leaves.Add(category);
            else
                CollectLeaves(category.Children, leaves);
        }
    }

    private ObjectResult CatalogFailure(string message)
    {
        var response = BaseResponse<object?>.Fail(message, StatusCodes.Status502BadGateway);
        return StatusCode(response.StateCode, response);
    }

    private static string NojoomFailureMessage(CardsApiException exception)
        => exception.ProviderStatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden
            ? "Nojoom catalog authentication failed. Check the configured Nojoom server credentials."
            : "The Nojoom catalog is currently unavailable. Please try again later.";

    private static string LikeCardFailureMessage(LikeCardApiException exception)
        => exception.ProviderStatusCode switch
        {
            StatusCodes.Status401Unauthorized =>
                "LikeCard catalog authentication failed. Check the configured LikeCard credentials.",
            StatusCodes.Status403Forbidden =>
                "LikeCard catalog access was blocked by the provider. Check the server IP allowlist and LikeCard credentials.",
            _ => "The LikeCard catalog is currently unavailable. Please try again later."
        };
}
