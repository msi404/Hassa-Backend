# Cash on delivery

Use `provider: 3` (`CashOnDelivery`) in the existing checkout requests. Provider values `0`, `1`, and `2` retain their existing online-payment meanings. The payment record uses `paymentType: 1` (`Cash`).

Cash is supported for orders containing only Nojoom `Device` or `DevicePremium` products with `isSubscription: false`. Digital cards, subscriptions, mixed physical/digital carts, saved cards, and save-card requests are rejected. The final total must be a positive whole amount in IQD. Normal stock, address ownership, recipient, phone, delivery time, and promotion validation still applies.

## Frontend flow

1. Populate the cart and save delivery information through `POST /api/v1/checkout/delivery-information`.
2. Start checkout:

```http
POST /api/v1/checkout
Authorization: Bearer <customer-token>
Content-Type: application/json

{
  "provider": 3,
  "deliveryAddressId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "savePaymentMethod": false
}
```

The response includes `provider: 3`, a local `paymentId`, an empty `redirectUrl`, and `paymentStatus: 0` (Pending). Display the amount due on delivery. No online payment screen is required.

3. Immediately confirm the returned payment ID:

```http
POST /api/v1/checkout/confirm
Authorization: Bearer <customer-token>
Content-Type: application/json

{
  "paymentId": "11111111-2222-3333-4444-555555555555"
}
```

Success means delivery is arranged: `fulfilled: true` and `paymentStatus: 0`. It does **not** mean cash was collected. The order contains its delivery information and `paymentProvider: 3`. Repeating confirmation reuses the attached delivery and does not issue digital cards. If Boxy returns an error, retain the payment ID and retry confirmation for the same order.

Instant checkout uses the same flow via `POST /api/v1/checkout/instant`, with `productId`, `quantity`, `deliveryAddressId`, and `deliveryInformation` in addition to `provider: 3`.

An authorized dashboard user can also approve a pending cash order with the existing order PUT endpoint. Approval and customer confirmation use the same payment lock to avoid competing dispatches.

## Boxy configuration and amount

Existing deployment configuration is reused:

```dotenv
Boxy__BaseUrl=https://api.tryboxy.com/api/v1/
Boxy__ApiKey=<environment-specific-key>
Boxy__ApiSecret=<environment-specific-secret>
Boxy__DeliveryFee=3000
Boxy__ReadyToPickUp=true
Boxy__PickUpType=PICK_UP
Boxy__DefaultPackageSize=M
BoxyDeliverySync__Enabled=true
BoxyDeliverySync__IntervalMinutes=5
```

Configure `Boxy__SavedPickUpAddressUid` if required for your merchant account. Use Boxy's sandbox URL and sandbox credentials when testing; deployment credentials are never sent by the frontend. The selected local province must have a Boxy province code.

Boxy receives `payment_type: COLLECT_ON_DELIVERY`. Its documented product prices and quantities determine the collection amount. The backend allocates the frozen checkout total across physical units, including taxes, promotions, offer discounts, and the configured store delivery fee. Integer rounding is distributed across units so their sum exactly matches the payment amount. For cash requests, `shipment_fee_type` is set to `BY_MERCHANT`, preventing an additional carrier charge to the customer. The merchant's actual Boxy shipping cost may differ from the store's configured delivery fee.

Before creating a cash shipment, the Boxy client looks up the existing order by `custom_id` (the Hassa order number). It reuses a matching shipment and only creates one after an explicit HTTP 404. A failed or inconclusive lookup stops dispatch. This helps recover when a prior create response was lost; the Boxy API documentation does not promise transactional idempotency across remote requests.

Boxy's existing background sync updates delivery/order status. `collected` means the pickup agent collected the package; it is not a cash payment status. Delivery status alone never changes a cash payment to Paid.

## Record cash collection

After delivery and verification of the courier receipt, a staff user with the `cashpayments.collect` permission records collection:

```http
POST /api/v1/cash-payments/11111111-2222-3333-4444-555555555555/collect
Authorization: Bearer <staff-token>
Content-Type: application/json

{
  "amount": 33000,
  "receiptReference": "BOXY-RECEIPT-001"
}
```

The amount must equal the stored payment total and the delivery must be Delivered. The endpoint rejects online payments, superseded payments, and cancelled/rejected/refunded orders. It updates payment and order to Paid atomically and records one successful transaction with staff ID, receipt reference, and time. Repeated collection requests do not add another successful transaction.

Grant this new permission through the existing role-permission management flow. Payment dashboard reads remain available through `/api/v1/payments`, with `?Provider=3` or `?PaymentType=1` filters. Cash payments are excluded from online gateway polling and verification returns their persisted status.

No database schema migration is needed for this feature; it uses the existing payment, transaction, order, and delivery tables. Existing provider enum numbers are unchanged.

## References and validation

- [Boxy introduction and COD calculation](https://tryboxy.apidog.io/introduction-834190m0)
- [Create order contract](https://tryboxy.apidog.io/create-order-13709320e0)
- [Lookup by custom ID](https://tryboxy.apidog.io/show-order-by-custom-id-13746736e0)
- [Delivery statuses](https://tryboxy.apidog.io/order-flow-statuses-838194m0)

Automated tests use local data and fake Boxy responses. Run a sandbox order through creation, courier delivery, and receipt collection before production rollout; no live shipment or cash collection is performed by those tests.
