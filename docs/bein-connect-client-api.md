# BeIN Connect client API

This document describes how a web or mobile client purchases and activates a BeIN Connect subscription through the Hassa Store API.

## Base URL and authentication

The current API version is `v1`. All BeIN, cart, checkout, and order endpoints require an access token:

```http
Authorization: Bearer <access-token>
Accept: application/json
```

Product browsing is public. New clients should use `/api/v1/...` paths. Legacy `/api/...` paths are currently rewritten to v1 but should not be used for new integrations.

All application responses use this envelope:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": "Optional message",
  "data": {}
}
```

## Purchase and activation sequence

```mermaid
sequenceDiagram
    participant Client
    participant Hassa as Hassa API
    participant Payment as Payment provider
    participant BeIN as BeIN Connect provider

    Client->>Hassa: Find CardPremium product
    Client->>Hassa: Create checkout
    Hassa->>Payment: Initiate payment
    Hassa-->>Client: paymentId and redirectUrl
    Client->>Payment: Complete payment
    Client->>Hassa: Confirm checkout using paymentId
    Hassa->>Payment: Verify payment
    Hassa-->>Client: Fulfilled card and pending subscription record
    Client->>Hassa: Get BeIN provinces
    Client->>Hassa: PUT customer details for orderItemId
    Hassa->>BeIN: Create subscription
    BeIN-->>Hassa: Subscription
    Hassa-->>Client: Stored subscription
```

Activation is a separate operation after payment and fulfillment. The activation endpoint does not charge the customer.

## 1. Find a BeIN product

```http
GET /api/v1/products?ProductType=1&IsPublished=true&OutOfStock=false
```

Select the intended BeIN product. A correctly configured product has:

| Field | Expected value |
|---|---|
| `productType` | `1` (`CardPremium`) |
| `isSubscription` | `true` |
| `premiumPlanId` | A nonempty BeIN plan ID |
| `outOfStock` | `false` |
| `isPublished` | `true` |

The client sends the product `id` when checking out. It should not use `apiProductId` as the checkout product identifier.

Product create and full update requests accept `"isSubscription": true`. Admin clients can update only this flag with:

```http
PATCH /api/v1/products/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "isSubscription": true
}
```

Product lists can be filtered with `GET /api/v1/products?IsSubscription=true`. Product GET, POST, PUT, PATCH, and related simplified product responses expose `isSubscription`; deleting a product continues to use the existing soft-delete endpoint.

## 2. Purchase the product

### Instant checkout

Instant checkout is the shortest flow for buying one BeIN subscription:

```http
POST /api/v1/checkout/instant
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "productId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "quantity": 1,
  "provider": 1,
  "appChannel": true,
  "promoCode": null,
  "paymentMethodId": null,
  "savePaymentMethod": false
}
```

BeIN purchases must use `quantity: 1`.

Payment provider values:

| Value | Provider |
|---:|---|
| `0` | ZainCash |
| `1` | QiCard |
| `2` | Tabadul |

Set `appChannel` to `true` for the mobile payment flow and `false` for a browser redirect flow. If `paymentMethodId` is supplied, the saved method's provider is used and `provider` is ignored. `paymentMethodId` and `savePaymentMethod: true` cannot be used together.

Example response:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": "Checkout initiated. Complete the payment using the redirect URL.",
  "data": {
    "order": {},
    "paymentId": "11111111-2222-3333-4444-555555555555",
    "tokenizationId": null,
    "redirectUrl": "https://payment-provider.example/checkout/...",
    "paymentStatus": 0
  }
}
```

Payment status values:

| Value | Status |
|---:|---|
| `0` | Pending |
| `1` | Paid |
| `2` | Failed |
| `3` | Refunded |

If `redirectUrl` is nonempty, open it and let the customer complete payment. For an app-channel provider, continue through that provider's mobile SDK flow.

### Cart checkout

The client can use the regular cart instead:

```http
POST /api/v1/cart/items
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "productId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "quantity": 1
}
```

Then initiate checkout:

```http
POST /api/v1/checkout
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "provider": 1,
  "appChannel": true,
  "promoCode": null,
  "paymentMethodId": null,
  "savePaymentMethod": false
}
```

## 3. Confirm payment and fulfill the product

After the provider payment flow finishes, send the `paymentId` returned by checkout:

```http
POST /api/v1/checkout/confirm
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "paymentId": "11111111-2222-3333-4444-555555555555"
}
```

The endpoint verifies payment and issues the underlying Nojoom product. When the product is `CardPremium` and has a `premiumPlanId`, the backend also creates one pending `BeinConnectSubscription` for the order item. A fulfilled response contains a card similar to:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": "Payment confirmed.",
  "data": {
    "paymentStatus": 1,
    "fulfilled": true,
    "error": null,
    "canRetry": false,
    "cards": [
      {
        "cardId": "99999999-8888-7777-6666-555555555555",
        "orderItemId": "12345678-1234-1234-1234-123456789012",
        "status": 1,
        "premiumPlanId": "configured-plan-id",
        "requiresBeinActivation": true,
        "beinSubscription": null
      }
    ]
  }
}
```

The client must wait until:

- `paymentStatus` is `1` (`Paid`);
- `fulfilled` is `true`;
- the relevant card has issued status; and
- `requiresBeinActivation` is `true`.

Card issuance status values are `0` (Pending), `1` (Issued), and `2` (Failed).

Use `cards[].orderItemId` to update and activate the subscription. Do not send `cardId` to the subscription endpoint.

An HTTP `202 Accepted` means payment verification or card issuance is still processing. The client may retry the same confirmation request after a short delay. Confirmation is protected against duplicate fulfillment.

## 4. Load provinces

Use this endpoint to populate the province selector in the activation form:

```http
GET /api/v1/bein/provinces
Authorization: Bearer <access-token>
```

Example response:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": null,
  "data": [
    {
      "id": 1,
      "name": "Province name",
      "prefix": "provider-prefix"
    }
  ]
}
```

Save and submit the province `id`. Do not submit its array position or name.

## 5. Complete and activate the subscription

```http
PUT /api/v1/bein/subscriptions/12345678-1234-1234-1234-123456789012
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "first_name": "Ahmed",
  "last_name": "Ali",
  "phone": "07701234567",
  "province_id": 1
}
```

Activation request fields:

| Field | Required | Description |
|---|---|---|
| `first_name` | Yes | Customer's first name |
| `last_name` | Yes | Customer's last name |
| `phone` | Yes | Valid Iraqi mobile number |
| `province_id` | Yes | ID returned by the provinces endpoint |

Accepted phone formats include `077...`, `7...`, `9647...`, `009647...`, and `+9647...`. Spaces, hyphens, and parentheses are removed. The server sends the normalized `+9647...` value to BeIN.

The client does not send `plan_id` or `client_name`. The server reads the plan from the purchased product's `PremiumPlanId`, and `clientName` is derived from the authenticated account's `User.FullName`.

The PUT request saves the customer details in the pending record and creates the subscription with BeIN. Its response is the auditable subscription record:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": "BeIN Connect customer information saved and subscription activated.",
  "data": {
    "id": "77777777-8888-9999-aaaa-bbbbbbbbbbbb",
    "orderItemId": "12345678-1234-1234-1234-123456789012",
    "userId": "aaaaaaaa-1111-2222-3333-bbbbbbbbbbbb",
    "provinceId": 1,
    "isClaimed": true,
    "clientName": "Account Owner",
    "phoneNumber": "9647701234567",
    "firstName": "Ahmed",
    "lastName": "Ali",
    "createdAt": "2026-09-12T18:00:00Z",
    "updatedAt": "2026-09-12T18:05:00Z"
  }
}
```

Activation is idempotent. Repeating the PUT for an activated order item does not create another provider subscription. The older `POST /api/v1/bein/activate` route remains available for existing clients, but new clients should use this PUT flow.

## Restoring activation state

To restore the screen after an app restart, fetch the order:

```http
GET /api/v1/orders/my-orders/{orderId}
Authorization: Bearer <access-token>
```

Each order item contains a nested `beinConnectSubscription`. Before activation, it contains the pending record with `isClaimed: false` and empty customer fields. After successful activation, the saved fields are returned with `isClaimed: true`. This nested object is present in both the customer's order endpoints and the general order endpoints, so it can be audited with the purchased item.

Each card summary also includes `orderItemId`, `requiresBeinActivation`, and `beinSubscription`. After activation, `requiresBeinActivation` becomes `false`; `beinSubscription` contains the stored provider response while `beinConnectSubscription` contains the customer information recorded by the application.

## Error handling

| Endpoint | HTTP status | Meaning and client action |
|---|---:|---|
| Checkout | `400` | Invalid product, quantity, cart, promo code, or payment settings. Show `message`. |
| Checkout | `502` | Payment provider rejected or could not initiate payment. Show `message`; retry only when appropriate. |
| Confirm | `202` | Payment or card issuance is pending. Retry after a short delay. |
| Confirm | `222` | LikeCard balance issue; not normally applicable to a Nojoom BeIN product. |
| Confirm | `409` | Payment confirmation did not complete. Refresh payment/order state. |
| Confirm | `502` | Card issuance failed. Show `message` and offer support/retry as directed by `canRetry`. |
| Provinces | `502` | BeIN provider is unavailable or returned an invalid response. Allow retry. |
| Subscription PUT | `400` | The item is not eligible, is not fulfilled, has the wrong quantity, lacks a plan, or contains invalid customer data. Show `message`. |
| Subscription PUT | `404` | The order item does not exist or does not belong to the authenticated user. |
| Subscription PUT | `502` | BeIN rejected the request, timed out, or is unavailable. Preserve the form and allow retry. |

The client should always check both the HTTP status and `isSuccess`. Provider API keys are backend credentials and must never be included in client requests.

## Backend prerequisites

Before a product can be sold and activated, the backend catalog entry must be published, use source `Nojoom`, use product type `CardPremium`, have `IsSubscription` enabled, have a cart limit of one, and have the correct `PremiumPlanId`. The deployed backend must also have a valid BeIN base URL and API key configured through deployment secrets.
