using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Repositories;

public sealed class PaymentPaidWebhookEventRepository(AppData context)
    : RepositoryBase<PaymentPaidWebhookEvent>(context);
