using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Payments;

public interface IPaymentGatewayFactory
{
    IPaymentGateway Resolve(PaymentProvider provider);
}

public sealed class PaymentGatewayFactory(IEnumerable<IPaymentGateway> gateways) : IPaymentGatewayFactory
{
    public IPaymentGateway Resolve(PaymentProvider provider)
    {
        var gateway = gateways.FirstOrDefault(g => g.Provider == provider);
        return gateway ?? throw new BadRequestException($"No payment gateway is registered for provider '{provider}'.");
    }
}
