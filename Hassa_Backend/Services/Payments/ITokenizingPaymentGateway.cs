using Hassa_Backend.Models.Payments;

namespace Hassa_Backend.Services.Payments;

/// Optional capability implemented by gateways that support saving a card and charging it later
/// (QiCard: payment tokens; Tabadul: bindings). Gateways that don't (ZainCash) simply don't implement
/// this - callers resolve IPaymentGateway as usual and probe for this interface when needed.
public interface ITokenizingPaymentGateway
{
    /// Starts a "save this card, don't charge anything" flow. Not every implementer supports this
    /// as a standalone call (e.g. Tabadul only creates a binding as a side effect of a real payment) -
    /// such gateways throw NotSupportedException.
    Task<InitiatePaymentResult> InitiateTokenizationAsync(TokenizationRequest request, CancellationToken cancellationToken = default);

    /// Charges a previously saved token/binding. Depending on the gateway this may still require a
    /// customer redirect (Tabadul: CVC entry) rather than a fully silent server-side charge (QiCard).
    Task<InitiatePaymentResult> ChargeTokenAsync(ChargeTokenRequest request, CancellationToken cancellationToken = default);
}
