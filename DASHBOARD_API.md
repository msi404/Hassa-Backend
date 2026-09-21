# Home dashboard API

`GET /api/v1/dashboard/summary` returns aggregate totals directly from the database. It is included in `/openapi/dashboard.json`, with typed response schemas, and excluded from `/openapi/app.json`.

## Filters

All filters are optional and intersect on the same set of non-deleted orders. Missing filters mean all records, including old orders; the default trend window does not restrict the totals.

| Query parameter | Meaning |
| --- | --- |
| `From` | Inclusive Baghdad order-creation date (`YYYY-MM-DD`). |
| `To` | Inclusive Baghdad order-creation date (`YYYY-MM-DD`). |
| `OrderStatus` | Existing enum: Pending=0, Processing=1, Confirmed=2, Sent=3, Delivered=4, Cancelled=5, Rejected=6, Refunded=7, Draft=8. |
| `PaymentStatus` | Order's payment status: Pending=0, Paid=1, Failed=2, Refunded=3. |
| `PaymentType` | Current linked payment's type: CreditCard=0, Cash=1. The existing Installment=2 enum value is also accepted. Historical attempts are irrelevant. |
| `DeliveryStatus` | Linked delivery's status: Pending=0, Dispatched=1, Delivered=2, Failed=3. |

Invalid enum values or reversed date ranges return 400 using the usual error envelope. Date filters convert Baghdad midnight to UTC and use an exclusive next-day upper bound; for example, `From=2026-09-21&To=2026-09-21` covers `[2026-09-20T21:00:00Z, 2026-09-21T21:00:00Z)`.

Payment/delivery creation timestamps never restrict selection. Missing or soft-deleted linked records fail their respective relationship filters. Without those filters, such orders remain eligible. Undated orders participate in unrestricted totals but cannot match dates or enter the trend.

## Response

Example for `?From=2026-09-20&To=2026-09-22`:

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": null,
  "data": {
    "generatedAtUtc": "2026-09-22T09:00:00Z",
    "ordersCount": 3,
    "paidOrderValueByCurrency": [
      { "currency": "IQD", "totalAmount": 25000.00 },
      { "currency": "USD", "totalAmount": 12.50 }
    ],
    "productsCount": 2,
    "deliveriesCount": 1,
    "ordersTrend": [
      { "date": "2026-09-20", "ordersCount": 1 },
      { "date": "2026-09-21", "ordersCount": 0 },
      { "date": "2026-09-22", "ordersCount": 2 }
    ]
  }
}
```

- `ordersCount`: each matching order once, regardless of item count or payment attempts.
- `paidOrderValueByCurrency`: stored `Order.TotalAmount`, summed only for matching orders whose `Order.PaymentStatus` is Paid. No discount recalculation or currency conversion. No additional order-status exclusions. Currencies with no matching paid orders are omitted; empty results return `[]`.
- `productsCount`: distinct product IDs across matching non-deleted order items. Quantities and products outside these orders do not increase the count.
- `deliveriesCount`: distinct, existing, non-deleted deliveries linked from matching orders.
- `ordersTrend`: ascending Baghdad calendar dates with zero-count days included. Both dates: the complete inclusive range. From only: From through today. To only: seven days ending on To. Neither: the last seven days including today. A future From with no To produces one date, From. Aggregate totals retain the open-ended filter in every case.
- `generatedAtUtc`: UTC time at the start of summary generation.

Counts and sums execute in SQL; only grouped currency totals and daily counts are materialized. No pagination is involved, and no payment transactions are downloaded or joined.

## Recent matching orders

`GET /api/v1/Orders` now accepts the same six filters. `OrderStatus` aliases the existing `Status`; conflicting values return 400. Existing `StartDate`/`EndDate` timestamp filters remain available and intersect if also supplied.

Use the same filters plus `PageNumber=1&PageSize=6&SortByDate=0`:

```http
GET /api/v1/Orders?From=2026-09-20&To=2026-09-22&PaymentType=1&DeliveryStatus=2&PageNumber=1&PageSize=6&SortByDate=0
```

The usual paginated envelope contains `items`, `pageNumber`, `pageSize`, `totalCount`, and `totalPages`. The OpenAPI response now describes full `OrderDTO` items; the existing `Fields` parameter may narrow them.

## Permissions and deployment

| Endpoint | Permission |
| --- | --- |
| Dashboard summary | `dashboard.getsummary` (new) |
| Reveal order serials | `dashboard.revealorderserials` (new, separate from summary and order-detail access) |
| Orders list | `orders.getall` (existing) |

Both require a valid JWT and their respective dynamic permission. SuperAdmin retains its existing bypass. No database schema migration is required.

Production does not automatically seed newly discovered permissions. A SuperAdmin can create and assign the new permission to an existing dashboard role with:

```http
POST /api/v1/RolePermission/assign-permission?roleName=Admin&subject=Dashboard&action=GetSummary
```

This existing endpoint creates the permission if absent and assigns it idempotently. Substitute the intended dashboard role. A separate create-permission request is unnecessary. The new summary does not require orders/payment/delivery/transaction list permissions; the recent-orders panel separately needs `orders.getall`.

Deploy the backend before the frontend expects the hosted endpoint. No production permission assignment or deployment is performed by this code change.

## Reveal an order's serial codes

```http
POST /api/v1/dashboard/orders/{orderId}/serials/reveal
Authorization: Bearer <dashboard access token>
```

No request body is required. This dashboard-only action requires `dashboard.revealorderserials`, allowing authorized staff to reveal an order's issued cards without being the customer. Customer reveal still enforces ownership.

`GET /api/v1/accounting/orders/{orderId}` includes `hasSerialCode` on each `orderItems[].cards[]` entry. Show the reveal action when any card has this flag. The flag means a stored code exists for an eligible card; it cannot guarantee that the configured decryption keys can read it. Normal order details continue to exclude serial values.

Example response (200):

```json
{
  "stateCode": 200,
  "isSuccess": true,
  "message": null,
  "data": {
    "orderId": "11111111-1111-1111-1111-111111111111",
    "serials": [
      {
        "cardId": "22222222-2222-2222-2222-222222222222",
        "orderItemId": "33333333-3333-3333-3333-333333333333",
        "productId": "44444444-4444-4444-4444-444444444444",
        "productName": "Gift card",
        "unitIndex": 0,
        "serialCode": "EXAMPLE-CODE",
        "validTo": null,
        "errorCode": null
      }
    ]
  }
}
```

Only issued, non-deleted cards belonging to active items in that order are returned, limited to valid quantity slots. Protected, provider-encrypted, and legacy plaintext serials are supported. The action only reads existing codes; it never purchases or issues cards, verifies payments, or saves decrypted values.

An existing order with no eligible codes returns 200 with `serials: []`. Missing/deleted orders return 404. If a stored code cannot be decrypted, that entry has `serialCode: null` and `errorCode: "SERIAL_UNAVAILABLE"`; other readable cards are still returned. Responses use `Cache-Control: no-store`. The audit log records the staff ID, order ID and count, never code values.

A SuperAdmin can create and assign the reveal permission to the intended role:

```http
POST /api/v1/RolePermission/assign-permission?roleName=Admin&subject=Dashboard&action=RevealOrderSerials
```

No schema migration is required. Apply the permission grant after deployment; it is not automatically granted by this change.

## OpenAPI snapshot

`src/dev/api.json` in this backend repository is generated from its actual MVC and OpenAPI configuration:

```sh
dotnet run --project tools/OpenApiExport
```

The exporter starts a temporary loopback metadata-only host and writes the full dashboard document. It does not configure a database or run application seeders, background jobs, or provider integrations. The separate frontend repository is untouched.
