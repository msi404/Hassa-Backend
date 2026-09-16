# Payment-paid webhook

The backend sends `POST` requests to one configured HTTPS endpoint owned by your frontend server when an order payment is confirmed `Paid`. The receiver can use `userId` to notify the correct customer and ask their app to refresh unclaimed BeIN subscriptions.

Gateway callbacks, manual verification, background reconciliation, and synchronous payment success all queue the same event type. Cash checkout and delivery do not queue it: recording cash collection does. These are server-to-server events; clients cannot report a payment as paid through this webhook.

## Setup

Apply the `AddPaymentPaidWebhookOutbox` EF migration before deploying this version against an existing database:

```sh
dotnet ef database update --project Hassa_Backend/Hassa_Backend.csproj
```

Configure the backend with environment variables:

```dotenv
PaymentPaidWebhook__Enabled=true
PaymentPaidWebhook__Url=https://your-frontend-server.example/webhooks/payment-paid
PaymentPaidWebhook__SigningSecret=<a-random-shared-secret-of-at-least-32-characters>
```

The receiver must know the same signing secret. Keep it on the two servers; do not embed it in browser or mobile code. Delivery is disabled by default. Paid events are still stored while disabled and are sent when delivery is enabled. Old payments are not bulk backfilled, but verifying an already-paid payment again can queue its missing event.

Optional settings: `PollIntervalSeconds` (default 5), `TimeoutSeconds` (default 10), and `BatchSize` (default 25), under `PaymentPaidWebhook`. `Testing:DisableBackgroundJobs` suppresses the sender. This webhook has its own `Enabled` switch and does not depend on `BackgroundJobs:Enabled`.

## Payload

```json
{
  "eventId": "11111111-2222-3333-4444-555555555555",
  "eventType": "payment.paid",
  "occurredAt": "2026-09-16T14:00:00Z",
  "paymentId": "11111111-2222-3333-4444-555555555555",
  "orderId": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
  "userId": "aaaaaaaa-1111-2222-3333-bbbbbbbbbbbb",
  "status": "Paid",
  "provider": "QiCard",
  "amount": 25000,
  "currency": "IQD",
  "unclaimedBeinOrderItemIds": ["12345678-1234-1234-1234-123456789012"]
}
```

`eventId` equals the local payment ID and stays identical across delivery attempts. `unclaimedBeinOrderItemIds` is a snapshot when the event is queued; it can be empty for payments without BeIN subscriptions. It contains order-item IDs for the subscription PUT route, not product or plan IDs. Query the unclaimed endpoint for current state because subscriptions may be claimed before a delayed event arrives.

## Verify and acknowledge

Every request includes:

- `X-Hassa-Event-Id`: the stable event ID.
- `X-Hassa-Timestamp`: Unix time in seconds for this delivery attempt.
- `X-Hassa-Signature`: `sha256=` followed by the lowercase hexadecimal HMAC-SHA256 signature.

Compute HMAC-SHA256 with the shared secret as UTF-8 bytes and the following UTF-8 message:

```text
<X-Hassa-Timestamp>.<exact raw JSON request body>
```

Use the raw request body before JSON parsing or reformatting. Compare the received and computed signatures using a constant-time comparison, reject timestamps outside a short tolerance (for example five minutes), and check that the header event ID matches `eventId` in the body.

After verifying the request, durably accept the event and return HTTP `2xx`. Deduplicate by `eventId` before triggering a customer notification; duplicate deliveries should also receive `2xx`.

The event is stored in the same database transaction as the payment and pending subscription changes. Delivery begins only after commit. Network errors, timeouts, redirects, and non-`2xx` responses are retried with exponential delay from 5 seconds up to 1 hour. Events survive backend restarts. Redirects are not followed. A successful HTTP response stops retries.

Delivery is at least once: a receiver may accept an event just before the backend fails to persist its acknowledgement, so duplicate HTTP deliveries are possible. Repeated payment callbacks reuse one persisted event per payment. The webhook does not activate BeIN or replace gateway payment verification.

## Fetch current unclaimed BeIN subscriptions

```http
GET /api/v1/bein/subscriptions/unclaimed
Authorization: Bearer <customer-access-token>
```

This endpoint returns only the authenticated customer's paid, unclaimed subscriptions. It excludes pending cash payments, cancelled/refunded orders, already claimed or legacy-activated subscriptions, and deleted records. No user ID is accepted from the caller.

When records exist, HTTP `200` returns the standard response envelope with `data` containing an array of `BeinConnectSubscriptionDTO` records. Each record includes `id`, `orderItemId`, customer fields, `isClaimed: false`, and timestamps. No plan ID is returned.

When there are none, it returns HTTP `200` with:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": null,
  "data": false
}
```

For a returned `orderItemId`, continue with `PUT /api/v1/bein/subscriptions/{orderItemId}` as described in [the BeIN client guide](bein-connect-client-api.md).
