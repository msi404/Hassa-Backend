# Product Purchase Flow

This document describes the customer purchase flow implemented by the Hassa backend, from adding a product to the cart through payment, digital issuance, or physical delivery.

The important rule is that `ProductType` does not determine the flow by itself. Fulfillment is selected from the combination of:

- `Product.Source`: `Nojoom` or `LikeCard`
- `Product.ProductType`: `Card`, `CardPremium`, `Device`, `DevicePremium`, or `Subscription`

`Product.IsKey` is catalog metadata and does not change the purchase or fulfillment path.

## Supported product matrix

| Source | Product type | Cart reservation | Fulfillment after payment | Customer result |
|---|---|---|---|---|
| Nojoom | `Card` | One Nojoom hold per unit | Purchase each hold through Nojoom | Redeemable card code |
| Nojoom | `CardPremium` | One Nojoom hold per unit | Same as `Card` | Redeemable card code |
| Nojoom | `Subscription` | One Nojoom hold per unit | Purchase each hold; a provider-confirmed sale is accepted even when no code is returned | Subscription confirmation and, when provided, a code |
| Nojoom | `Device` | Live availability check; no provider hold | Create a Boxy delivery | Physical shipment |
| Nojoom | `DevicePremium` | Same as `Device` | Same as `Device` | Physical shipment |
| LikeCard | `Card` | Live availability check; no provider hold | Create one LikeCard bulk order and retrieve serials | Redeemable serial |
| LikeCard | `CardPremium` | Same as `Card` | Same as `Card` | Redeemable serial |
| LikeCard | `Subscription` | Same as `Card` | Same as `Card` | Redeemable serial |
| LikeCard | `Device` / `DevicePremium` | Live availability check only | **No fulfillment path is implemented** | Unsupported combination |

LikeCard fulfillment actually treats every non-device type as a digital serial product. Nojoom digital fulfillment explicitly supports only `Card`, `CardPremium`, and `Subscription`. The dashboard should therefore avoid publishing source/type combinations outside the supported rows above. The current product validators do not enforce this matrix.

## End-to-end flow

```mermaid
flowchart TD
    A[Authenticated customer] --> B[Add product to Draft order/cart]
    B --> C[Validate local and provider availability]
    C --> D{Nojoom digital product?}
    D -- Yes --> E[Create one provider hold per unit]
    D -- No --> F[No persistent provider reservation]
    E --> G{Cart contains a Nojoom device?}
    F --> G
    G -- Yes --> H[Save delivery information and select owned address]
    G -- No --> I[Delivery data not required]
    H --> J[Optional promotion preview]
    I --> J
    J --> K[POST /api/Checkout]
    K --> L[Create Payment and initial transaction]
    L --> M[Customer completes gateway flow]
    M --> N[Callback, verify, or reconciliation updates payment]
    N --> O[POST /api/Checkout/confirm]
    O --> P{Fulfillment kind}
    P -- Nojoom digital --> Q[Purchase held units]
    P -- LikeCard digital --> R[Create/poll bulk order]
    P -- Nojoom device --> S[Dispatch with Boxy]
    Q --> T[Store encrypted issuance records]
    R --> T
    S --> U[Track delivery in background]
```

All app endpoints in this flow require an authenticated user unless explicitly described as a payment-provider callback.

### 1. Add products to the cart

Use `POST /api/Cart/items`:

```json
{
  "productId": "00000000-0000-0000-0000-000000000000",
  "quantity": 1
}
```

The cart is an `Order` with `Status = Draft`. The backend loads the current user's existing draft order or creates one. When the item is added, the order item takes a snapshot of the product's name, price, discount, tax, and currency. Later catalog price changes therefore do not update that cart line automatically.

Before accepting the item, the backend verifies:

- the product exists, is published, and is not locally marked out of stock;
- the requested total quantity does not exceed `CartLimit` when the limit is greater than zero;
- every item in the cart uses the same currency;
- the upstream provider still has the product and reports it as available.

Reservation behavior differs by type:

- Nojoom `Card`, `CardPremium`, and `Subscription`: the backend calls Nojoom's hold endpoint once per unit and stores the opaque hold IDs on the order item.
- Nojoom devices and all LikeCard items: the backend performs a live availability check but has no provider reservation to persist. If either provider reports that a product is unavailable, the backend marks the local product out of stock and unpublished before returning HTTP `410 Gone`.

Updating a quantity uses `PUT /api/Cart/items/{itemId}`. A quantity of `0` removes the item. Removing or changing cart items clears any previously applied promotion. When the last item is removed, saved delivery information is also cleared.

When a Nojoom digital quantity is reduced, extra hold IDs are removed locally. Nojoom has no explicit release endpoint in this integration, so those provider holds must expire provider-side.

### 1a. Add an offer bundle to the cart

Use `POST /api/Cart/offers/{offerId}`. One request adds one unit of every product configured in the offer. The offer must be active, inside its date window, contain available products, and use one currency. The same provider availability checks and Nojoom hold rules used for normal cart items also apply.

`Offer.DiscountPrice` is the total discount for the whole bundle, not a discount repeated on every product. The backend distributes that amount proportionally using each product's price after its normal product discount. Each share is stored on its order item as `OfferDiscountAmount`; any rounding remainder is distributed in `0.01` currency-unit increments so the item shares add up to the bundle discount.

For example, if an offer contains products worth `10,000` and `20,000` after their normal discounts and its `DiscountPrice` is `6,000`, the order-item offer discounts are `2,000` and `4,000` respectively.

The cart rules are:

- only one offer may be attached to a cart;
- products already present separately must be removed before adding an offer that contains them;
- promotion codes cannot be combined with an offer;
- adding, removing, or changing any cart item clears the offer and its allocated discounts, but leaves the products in the cart at their normal prices;
- the saved item-level allocation is a checkout snapshot, so editing the offer later does not change an existing cart.

Offer availability is all-or-nothing. An offer is effectively active only when every configured product still exists, is published, and is locally in stock. Offer list/detail responses retain every configured item and expose `isAvailable` and `unavailableReason`; an unavailable product is never silently removed from the displayed bundle. The offer itself returns `isActive = false` and an `unavailableReason` when any item is unavailable.

Adding or checking out an unavailable offer returns HTTP `409` and identifies the affected product. Checkout revalidates both the offer and every cart product before initiating payment, including soft-deleted products that normal catalog queries hide. Deleting a product automatically disables all offers containing it in the same transaction. Product deletion is rejected while the product belongs to a pending, confirmed, processing, or sent order, so an in-flight paid purchase cannot lose the product required for fulfillment.

An inactive offer may be prepared with an unpublished or out-of-stock product, but it cannot be activated until every product is available. Deleted products cannot be added to either active or inactive offers. Discovering an unavailable Nojoom or LikeCard product also unpublishes it, so even if provider synchronization later marks it in stock, an administrator must review and republish it before it can make an offer available again.

Offer-aware totals are calculated as:

```text
Subtotal             = sum(UnitPrice * Quantity)
Product discount     = sum(UnitDiscount * Quantity)
Offer discount       = sum(OrderItem.OfferDiscountAmount)
DiscountAmount       = product discount + offer discount
Tax                  = sum(UnitTax * Quantity)
Total                = max(0, Subtotal - DiscountAmount + Tax)
```

### 2. Collect delivery details for physical devices

This step is required only when the order contains at least one Nojoom `Device` or `DevicePremium`.

First save recipient details on the current draft order with `POST /api/Checkout/delivery-information`:

```json
{
  "recipientName": "Customer Name",
  "phoneNumber": "07XXXXXXXXX",
  "additionalPhoneNumber": null,
  "preferredDeliveryTime": 0,
  "note": "Call before arrival"
}
```

The primary and optional secondary phone numbers must be valid Iraqi mobile numbers. `preferredDeliveryTime` is required.

The checkout request must also contain `deliveryAddressId`. The address must exist and belong to the current user. If a mixed cart contains any physical device, the delivery requirements apply to the entire checkout.

### 3. Preview and apply a promotion (optional)

Use `POST /api/Checkout/promotion/preview` before checkout to validate a code and display the resulting totals:

```json
{
  "promoCode": "PROMO-CODE"
}
```

Promotion evaluation checks its active date window, global and per-user usage limits, eligible phone numbers, and configured product/brand/platform scope. The checkout endpoint evaluates the code again rather than trusting the preview. Promotion preview and checkout reject a promo code when the cart has an offer.

Order totals are calculated as:

```text
Subtotal             = sum(UnitPrice * Quantity)
Item discount        = sum(UnitDiscount * Quantity)
Promotion discount   = evaluated promo discount
Tax                  = sum(UnitTax * Quantity)
Total                = max(0, Subtotal - item discounts - promotion discount + Tax)
```

### 4. Save and manage payment methods

Standalone card setup currently uses QiCard (`provider = 1`):

1. Call `POST /api/UserPaymentMethods/tokenize` with an absolute frontend `returnUrl`.
2. The backend creates one `UserPaymentMethods` row with status `Pending` and returns its ID as
   `tokenizationId`, together with the provider-hosted `redirectUrl`.
3. Open `redirectUrl` and let the customer complete the provider form.
4. After the provider returns to the frontend, call
   `POST /api/UserPaymentMethods/{tokenizationId}/verify`. This actively fetches authoritative
   provider status, encrypts the returned token, and changes the same row to `Active`.
5. `GET /api/UserPaymentMethods/{tokenizationId}/status` reads the locally known setup state;
   `GET /api/UserPaymentMethods` lists active, unexpired methods only.

QiCard webhooks and background reconciliation run the same idempotent completion logic, so a
public webhook is recommended but is no longer the frontend's only recovery path. Provider tokens
are encrypted with the persisted ASP.NET Data Protection key ring; raw token-bearing status
responses are not stored in the payment-method table.

Setup status values are `Active = 0`, `Pending = 1`, `Failed = 2`, and `Expired = 3`. The first
active method becomes the default. Use `PUT /api/UserPaymentMethods/{id}/default` to change it and
`DELETE /api/UserPaymentMethods/{id}` to remove a method. Deleting the default promotes the newest
remaining active method.

QiCard saved-card checkout is customer-initiated and sends `recurrent = false`. New standalone
tokens request `NON_RECUR`; because the cardholder authenticated that token during setup, the
server-to-server token charge can send `withoutAuthenticate = true` rather than attempting a second
3DS flow without browser/card data. This is controlled by `QiCard:AllowUnauthenticatedTokenCharges`
and is enabled for UAT; keep it disabled in production unless QiCard approves it for that terminal.
`UNAUTH` tokens are authentication-only and `AUTH` is reserved for flows that genuinely require
broader or recurring capability.

Tabadul cannot save a card without charging an order. When Tabadul returns a binding after a paid
checkout, the backend stores or refreshes it in `UserPaymentMethods`. ZainCash does not support
saved methods.

### 5. Start checkout and payment

Use `POST /api/Checkout`:

```json
{
  "provider": 0,
  "deliveryAddressId": null,
  "comments": null,
  "promoCode": null,
  "appChannel": false,
  "paymentMethodId": null,
  "savePaymentMethod": false
}
```

Payment provider enum values are:

| Value | Provider |
|---:|---|
| `0` | ZainCash |
| `1` | QiCard |
| `2` | Tabadul |

During checkout the backend:

1. Loads the authenticated user's non-empty draft order.
2. Enforces delivery address and recipient information for Nojoom device orders.
3. Verifies that a supplied address belongs to the user.
4. Re-evaluates the supplied promotion.
5. Rechecks every product against its provider and backfills missing Nojoom digital holds.
6. Saves comments, delivery address, promotion, and calculated totals.
7. Initiates the selected payment gateway.
8. Creates a `Payment` and an initial `PaymentTransaction` and links the payment to the order.
9. Changes the order from `Draft` to `Pending` when payment registration succeeds.

The response contains the order, the backend `paymentId`, the gateway `redirectUrl`, and the payment status. The client must retain `paymentId`; it is required by the confirmation step.

If `paymentMethodId` is present, the backend requires an owned, active, unexpired method, decrypts
its token, and ignores the request's `provider`; the saved method's provider is authoritative.
`appChannel` selects the mobile-app path where a gateway supports it. A token charge that succeeds
synchronously completes the normal paid-order transition immediately and is not regressed to
`Pending` by checkout. Tabadul may also return a new/updated binding after an ordinary paid order.

For pay-and-save, leave `paymentMethodId = null` and send `savePaymentMethod = true`. The backend
persists that consent on the payment, asks QiCard for a `NON_RECUR` token, and stores the encrypted
token only after the payment is verified as paid. Callback, manual verification, reconciliation,
and `POST /api/Checkout/confirm` all run the same idempotent capture logic. Supplying both
`paymentMethodId` and `savePaymentMethod = true` is rejected. ZainCash does not support this flag.

If gateway registration fails, a failed payment record and transaction are still stored, but checkout returns `502` and the order remains `Draft` so the customer can retry.

> Current currency constraint: cart lines must share their product currency, but the gateway request and payment records are currently hard-coded to `IQD`. Products sold through this checkout should therefore use `IQD` unless the payment implementation is changed.

### 6. Complete and record payment

The customer follows `redirectUrl` or completes the relevant app SDK flow. Payment state can then be updated by any of these mechanisms:

- provider callback:
  - `GET /api/payments/callback/zaincash`
  - `GET /api/payments/callback/tabadul`
  - `POST /api/payments/callback/qicard`
- customer-driven verification: `GET /api/payments/{paymentId}/verify`
- the background reconciliation worker, which rechecks eligible payments still marked `Pending`.

Callbacks update `Payment`, append a status transaction when the state changes, and update the order:

| Payment result | Payment status | Order status |
|---|---|---|
| Successful | `Paid` | `Confirmed` initially |
| Failed/cancelled | `Failed` | `Rejected` |
| Refunded/reversed | `Refunded` | `Refunded` |
| Still incomplete | `Pending` | Existing order status is retained |

For a paid physical order, callback/verification processing also attempts Boxy dispatch if no delivery exists. Repeated callbacks with the same state are ignored, except that a paid device order with a missing delivery retries dispatch.

### 7. Confirm and fulfill the purchase

After the customer returns from the payment flow, call `POST /api/Checkout/confirm`:

```json
{
  "paymentId": "00000000-0000-0000-0000-000000000000"
}
```

This call is required for digital fulfillment. A payment callback records payment success, but does **not** issue Nojoom or LikeCard digital products.

The confirmation endpoint:

1. Verifies that the payment belongs to the authenticated user.
2. Queries the payment provider directly using its provider reference.
3. If payment is not `Paid`, updates the payment status and returns `Fulfilled = false` without issuing or dispatching anything.
4. If paid, marks the payment and order paid, moves the order into processing, and creates a Boxy delivery if required and not already created.
5. Runs both digital fulfillment handlers. Only the handler matching each item's source/type performs work.
6. Returns the current order, payment status, fulfillment result, any issuance error, and issued card data.

#### Nojoom digital fulfillment

For each unit of a Nojoom `Card`, `CardPremium`, or `Subscription`:

1. Ensure a hold ID exists, creating a missing hold when possible.
2. Create one `CardIssuance` row for the hold if it does not already exist.
3. Purchase the held unit through Nojoom.
4. For cards, require a successful result containing a card code.
5. For subscriptions, accept a provider-confirmed `sold` result even when it has no code.
6. Protect any returned code with ASP.NET Data Protection before saving it; plaintext is not persisted for new records.

#### LikeCard digital fulfillment

For LikeCard `Card`, `CardPremium`, and `Subscription` items:

1. Submit all LikeCard items in the order as one provider bulk order.
2. Create one `CardIssuance` row per purchased unit.
3. Poll the bulk-order details up to five times, with one second between attempts, for encrypted serials.
4. Decrypt each serial only to validate it, while retaining the encrypted provider value in storage.
5. Return a retryable incomplete result if some serials are still pending.

#### Physical device fulfillment

Nojoom `Device` and `DevicePremium` items are sent to Boxy. The Boxy request contains only physical Nojoom items, their quantities and charged unit values, the selected address, recipient phones, delivery preference, notes, and order number.

The shipment is `PREPAID` because dispatch occurs after verified payment. Its initial order status is:

- `Processing` when Boxy creates a pending delivery;
- `Sent` when the delivery is immediately ready/dispatched.

The Boxy synchronization worker later maps provider delivery changes to the local order: pending to `Processing`, dispatched/in transit to `Sent`, delivered to `Delivered`, and failed/cancelled/returned to `Cancelled`.

#### Mixed carts

A cart may contain digital items and a Nojoom physical device if all items use the same currency. Confirmation performs both Boxy dispatch and digital issuance.

For a mixed order, the final order status is delivery-driven (`Processing` or `Sent`) even if some digital issuance is still pending. Callers must inspect `Fulfilled`, `Error`, and individual card statuses instead of using the order status alone to decide whether all digital items are ready.

## Reading purchased digital products

The confirmation response can contain the newly issued codes. Later, use the order-history endpoints:

- `GET /api/Orders/my-orders` — current user's paged order list. Each order includes safe card
  summaries whose `cardId` is the `CardIssuance.Id` required by the reveal endpoint; redeemable
  codes remain omitted.
- `GET /api/Orders/my-orders/{orderId}` — owned order plus card summaries. Summaries intentionally omit redeemable codes.
- `POST /api/Orders/my-orders/{orderId}/cards/{cardId}/reveal` — decrypt and return one owned issued card.

The reveal operation returns an empty code unless the issuance status is `Issued`. Ownership is checked using both the authenticated user and order.

## Status interpretation and retry behavior

Payment completion, order completion, and item issuance are separate states:

| Layer | Important states | Meaning |
|---|---|---|
| Payment | `Pending`, `Paid`, `Failed`, `Refunded` | Result of the money movement |
| User payment method | `Active`, `Pending`, `Failed`, `Expired` | Saved-token setup and usability |
| Order | `Draft`, `Pending`, `Confirmed`, `Processing`, `Sent`, `Delivered`, `Rejected`, `Cancelled`, `Refunded` | Overall checkout/delivery lifecycle |
| Card issuance | `Pending`, `Issued`, `Failed` | Per-unit digital delivery result |
| Delivery | `Pending`, `Dispatched`, `Delivered`, `Failed` | Boxy shipment lifecycle |

Safe recovery actions are:

- Gateway initiation failed: retry `POST /api/Checkout`; the cart remains `Draft`.
- Payment remains pending: wait for a callback, call the payment verify endpoint, or allow reconciliation to update it.
- Payment-method setup remains pending: call `POST /api/UserPaymentMethods/{id}/verify`; webhook and background reconciliation are fallback paths.
- Digital issuance is pending or partially complete: call `POST /api/Checkout/confirm` again with the same `paymentId`. Existing issuance rows and issued serials are reused rather than creating a new purchase. Nojoom retries rows that are not yet issued; LikeCard refetches serials for pending rows from the existing bulk order.
- A LikeCard issuance marked `Failed` is not changed back to `Pending` by confirmation. It requires operational investigation or an explicit recovery implementation.
- Physical payment is paid but dispatch was interrupted: a repeated callback/verification or confirmation retries dispatch while `DeliveryId` is missing.

Provider calls and database writes cannot form one distributed transaction. A provider may accept a hold, charge, bulk order, card purchase, or delivery before a later local database operation fails. The retry checks above reduce duplication, but operations teams should use `PaymentTransaction`, `CardIssuance`, and `Delivery.ExternalReference` when reconciling exceptional cases.

## Implementation map

- Product classification: [`Models/Enums/ProductEnum.cs`](Hassa_Backend/Models/Enums/ProductEnum.cs)
- Cart creation, validation, and price snapshots: [`Services/CartService.cs`](Hassa_Backend/Services/CartService.cs)
- Provider availability and Nojoom holds: [`Services/CartReservationService.cs`](Hassa_Backend/Services/CartReservationService.cs)
- Checkout and promotion application: [`Services/CheckoutService.cs`](Hassa_Backend/Services/CheckoutService.cs)
- Payment records, callbacks, verification, and reconciliation: [`Services/Payments/PaymentGatewayService.cs`](Hassa_Backend/Services/Payments/PaymentGatewayService.cs)
- Encrypted saved methods, defaults, deletion, and token usability: [`Services/Payments/UserPaymentMethodService.cs`](Hassa_Backend/Services/Payments/UserPaymentMethodService.cs)
- Digital issuance and fulfillment confirmation: [`Services/Fulfillment/FulfillmentService.cs`](Hassa_Backend/Services/Fulfillment/FulfillmentService.cs)
- Physical device dispatch: [`Services/Delivery/BoxyDeliveryDispatchService.cs`](Hassa_Backend/Services/Delivery/BoxyDeliveryDispatchService.cs)
- Delivery status synchronization: [`Services/BackgroundJobs/BoxyDeliverySyncService.cs`](Hassa_Backend/Services/BackgroundJobs/BoxyDeliverySyncService.cs)

## Low-level provider endpoints

`POST /api/Cards/hold` and `POST /api/Cards/purchase` are dashboard-facing Nojoom passthrough endpoints. They bypass the customer cart, payment ownership checks, order state, encrypted issuance records, and normal retry protections. They are not substitutes for `POST /api/Checkout` and `POST /api/Checkout/confirm` in the customer purchase flow.
