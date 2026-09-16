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
    Hassa->>Hassa: Create pending subscription on confirmed payment
    Hassa-->>Client: Payment and fulfillment state
    Client->>Hassa: Get BeIN provinces
    Client->>Hassa: PUT customer details for orderItemId
    alt Form phone differs from account phone
        Hassa-->>Client: 202, requiresOtp=true; send OTP to form phone
        Client->>Hassa: POST subscriptions/{orderItemId}/otp/verify with phone and otp_code
        Hassa->>Hassa: Verify and consume OTP
        Hassa-->>Client: verificationToken and expiresAt
        Client->>Hassa: Repeat PUT with same phone and verification_token
    end
    Hassa->>BeIN: Create subscription
    BeIN-->>Hassa: Subscription
    Hassa-->>Client: Stored subscription
```

Activation is a separate operation after confirmed payment. Gateway verification, callbacks, and reconciliation create one pending subscription per eligible purchased item; card issuance is not an activation prerequisite. The activation endpoint does not charge the customer.

For cash-on-delivery premium devices, checkout and delivery leave payment pending and do not create or activate a BeIN subscription. `requiresBeinActivation` remains `false` until staff records cash collection and payment becomes `Paid`. Collection creates an unclaimed subscription; the customer then completes the same PUT/OTP flow. Delivery status alone does not enable activation.

## 1. Find a BeIN product

```http
GET /api/v1/products?ProductType=1&IsPublished=true&OutOfStock=false
```

Select the intended BeIN product. A correctly configured product has:

| Field | Expected value |
|---|---|
| `productType` | `1` (`CardPremium`) |
| `isSubscription` | `true` |
| `outOfStock` | `false` |
| `isPublished` | `true` |

Plan IDs are internal catalog configuration and are never returned in product, subscription, or fulfillment responses. The client sends the product `id` when checking out. It should not use `apiProductId` as the checkout product identifier.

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

The endpoint verifies payment and issues the underlying Nojoom product. Confirmed payment creates one pending `BeinConnectSubscription` for every configured `CardPremium` subscription or `DevicePremium` item. This also happens through gateway callbacks and reconciliation, without requiring this confirmation endpoint. A fulfilled response contains a card similar to:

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
        "requiresBeinActivation": true,
        "beinSubscription": null
      }
    ]
  }
}
```

The client must wait until:

- `paymentStatus` is `1` (`Paid`);
- the relevant order item has a pending `beinConnectSubscription` with `isClaimed: false`.

Card issuance may still be pending; it does not prevent activating an already-paid subscription.

Card issuance status values are `0` (Pending), `1` (Issued), and `2` (Failed).

Use the purchased order item ID (also available as `cards[].orderItemId`) to update and activate the subscription. Do not send `cardId` to the subscription endpoint.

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
| `verification_token` | After separate OTP verification | Proof returned by the OTP verification endpoint; omit on the initial request |
| `otp_code` | No | Older clients may still submit the six-digit code directly in the PUT |
| `otp_channel` | No | `1` for SMS (default), `2` for WhatsApp |

Accepted phone formats include `077...`, `7...`, `9647...`, `009647...`, and `+9647...`. Spaces, hyphens, and parentheses are removed. The server sends the normalized `+9647...` value to BeIN.

The client does not send `plan_id` or `client_name`. The server reads the plan from the purchased product's `PremiumPlanId`, and `clientName` is derived from the authenticated account's `User.FullName`.

When the normalized form phone matches the authenticated account phone, the PUT activates immediately. For a different phone, the first PUT sends a code using the existing OTP service and returns HTTP `202` with `data.requiresOtp: true` and `data.isClaimed: false`. No customer fields are saved and no BeIN activation is attempted yet.

Keep the form values, then verify the received code through the new endpoint:

```http
POST /api/v1/bein/subscriptions/12345678-1234-1234-1234-123456789012/otp/verify
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "phone": "07801234567",
  "otp_code": "123456"
}
```

This verifies and consumes the OTP without activating the subscription or saving the form. HTTP `200` returns:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": "Phone verified. Submit verification_token with the subscription PUT to activate.",
  "data": {
    "verified": true,
    "verificationToken": "<opaque-protected-proof>",
    "expiresAt": "2026-09-16T15:05:00Z"
  }
}
```

The proof is valid for five minutes and is bound to the authenticated user, purchased order item, and normalized phone number. Submit `data.verificationToken` as `verification_token` with the original form to activate:

```http
PUT /api/v1/bein/subscriptions/12345678-1234-1234-1234-123456789012
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "first_name": "Ahmed",
  "last_name": "Ali",
  "phone": "07801234567",
  "province_id": 1,
  "verification_token": "<opaque-protected-proof>"
}
```

The PUT rechecks ownership, paid status, and the proof before contacting BeIN. A proof cannot authorize another order item or phone. Verification of another user's item returns `404`; invalid, expired, consumed, or malformed codes return `400`. Both requests are rate limited. Verification requires an eligible, paid, unclaimed subscription, including for cash orders.

Do not verify through the login OTP endpoint. OTP codes expire after five minutes and allow three incorrect attempts. To resend, repeat the form without `otp_code` or `verification_token`. Existing clients may still supply `otp_code` directly in the PUT. A successful verification consumes the code; use the returned proof afterwards. If activation fails, the proof can be retried for the same item and phone until it expires. Once it expires, request and verify a new code. This flow never changes the account phone.

After verification (or immediately for the account phone), the PUT saves the customer details in the existing pending record and activates with BeIN. The HTTP `200` response is the auditable subscription record:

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
    "requiresOtp": false,
    "clientName": "Account Owner",
    "phoneNumber": "9647701234567",
    "firstName": "Ahmed",
    "lastName": "Ali",
    "createdAt": "2026-09-12T18:00:00Z",
    "updatedAt": "2026-09-12T18:05:00Z"
  }
}
```

Activation is idempotent. Repeating the PUT for an activated order item does not create another provider subscription. The former `POST /api/v1/bein/activate` endpoint has been removed. All clients must use this PUT flow.

## Restoring activation state

To fetch all paid, unclaimed subscriptions for the signed-in user, call `GET /api/v1/bein/subscriptions/unclaimed`. The response envelope contains `data: [...]` when records exist and `data: false` when none exist. Pending cash payments and already claimed subscriptions are excluded. Your frontend server can receive a signed `payment.paid` webhook and ask the user's app to refresh this list; see [webhook setup and payload](payment-paid-webhook.md).

To restore the screen after an app restart, fetch the order:

```http
GET /api/v1/orders/my-orders/{orderId}
Authorization: Bearer <access-token>
```

Each order item contains a nested `beinConnectSubscription`. Before activation, it contains the pending record with `isClaimed: false` and empty customer fields. After successful activation, the saved fields are returned with `isClaimed: true`. This nested object is present in both the customer's order endpoints and the general order endpoints, so it can be audited with the purchased item.

Each card summary also includes `orderItemId`, `requiresBeinActivation`, and `beinSubscription`. After activation, `requiresBeinActivation` becomes `false`; `beinSubscription` contains the stored provider response with internal plan identifiers removed, including nested identifiers while `beinConnectSubscription` contains the customer information recorded by the application.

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
| Subscription PUT | `400` | The item is unpaid, has no pending subscription, is ineligible, has the wrong quantity, or contains invalid customer data or an invalid/expired OTP. Show `message`. |
| Subscription PUT | `202` | OTP sent to a different phone. Verify it, then resubmit the form with `verification_token`; activation has not occurred. |
| Subscription PUT | `429` | Request/verification limit reached. Wait or request a new code as directed. |
| Subscription PUT | `503` | OTP delivery failed; activation was not attempted. |
| OTP verification | `400` | Code is invalid, expired or consumed, or the subscription is not eligible. No proof is returned. |
| OTP verification | `404` | The order item does not exist or belongs to another user. |
| Subscription PUT | `404` | The order item does not exist or does not belong to the authenticated user. |
| Subscription PUT | `502` | BeIN rejected the request, timed out, or is unavailable. Preserve the form and allow retry. |

The client should always check both the HTTP status and `isSuccess`. Provider API keys are backend credentials and must never be included in client requests.

## Backend prerequisites

Before a product can be sold and activated, the backend catalog entry must be published, use source `Nojoom`, use product type `CardPremium`, have `IsSubscription` enabled, have a cart limit of one, and have the correct `PremiumPlanId`. The deployed backend must also have a valid BeIN base URL and API key configured through deployment secrets.
