import fs from 'node:fs';
import assert from 'node:assert/strict';

const target = 'C:/Users/global_pc_2026/Desktop/Work/hassa_store_dashboard_v2/src/dev/api.json';
const source = 'https://store-api-prod.hassa.net/openapi/dashboard.json';
const original = fs.readFileSync(target, 'utf8');
const document = JSON.parse(original);
const before = structuredClone(document);
const hosted = JSON.parse(fs.readFileSync('.artifacts/accounting-openapi/hosted-dashboard.json', 'utf8'));
const dependencies = new Set();
const accountingSchema = name => /^(Accounting|Dashboard|PagedListOfAccounting|BaseResponseOfAccounting|BaseResponseOfDashboard)/.test(name);
function collect(value) {
  if (!value || typeof value !== 'object') return;
  if (value.$ref?.startsWith('#/components/schemas/')) {
    const name = value.$ref.slice('#/components/schemas/'.length);
    if (!dependencies.has(name)) {
      assert(hosted.components.schemas[name], `Missing hosted schema: ${name}`);
      dependencies.add(name);
      collect(hosted.components.schemas[name]);
    }
  }
  Object.values(value).forEach(collect);
}
const definitions = {
  '/summary': ['GetSummary', 'Paid-order and sales totals per currency for an inclusive Baghdad date range. Not paginated. Current-state reporting: subsequent refunds/status changes can restate previous periods.'],
  '/sales': ['GetSales', 'Daily or monthly sales buckets, not paginated. For a selected currency, periods without sales have zero totals. With Currency empty, currencies observed in the range have separate series. A monthly bucket starts on the first day of the month, but only the requested dates contribute.'],
  '/paid-orders': ['GetPaidOrders', 'Paginated currently paid orders with customer contact summaries, sorted by first successful payment date descending then order ID. totalCount covers all matching orders; totalPages = ceiling(totalCount / pageSize). Payment retries do not duplicate orders.'],
  '/inventory': ['GetInventory', 'Current local supplier-availability snapshot, not historical stock quantities. Product counts cover all filtered products, not just the selected page. Sorted by title then product ID. Soft-deleted products are excluded. Physical stocktaking is deferred. No date or currency filters.'],
  '/orders/{id}': ['GetOrderDetails', 'Full detail for one order in any status, including unpaid, refunded and soft-deleted orders. Includes customer, address/region/province, stored order items, current catalog links, payments, transaction history, delivery, promotion/offer, card issuance summaries and beIN registration/claim details. No filters or pagination; linked collections belong to this order. Missing single relationships are null and missing collections are empty arrays. Provider payloads, credentials and redeemable card codes are excluded.']
};
const parameterDocs = {
  From: 'Inclusive local date at UTC+03:00 (Baghdad). Defaults to the first day of the To month. Supported years 2009–9998; From must not exceed To; maximum inclusive range is 366 days.',
  To: 'Inclusive local date at UTC+03:00 (Baghdad). Defaults to today in Baghdad. Applied to the first recorded successful payment transaction, not order creation or last update.',
  Currency: 'Defaults to IQD. Trimmed and normalized to uppercase. Use an empty query value (Currency=) for separate totals per currency; no exchange-rate conversion. Nonempty values must contain three ASCII letters.',
  Granularity: 'Daily (0, default) or Monthly (1). Query enum names or numeric values are accepted. Response granularity is numeric.',
  PageNumber: 'One-based page number; defaults to 1. (PageNumber - 1) * PageSize must not exceed 2147483647.',
  PageSize: 'Number of items per page; defaults to 25. Allowed range: 1–100.',
  Source: 'Optional supplier filter: Nojoom (1) or LikeCard (2). Accepts enum name or numeric value.',
  ProductType: 'Optional filter: Card (0), CardPremium (1), Device (2), DevicePremium (3), Subscription (4). Accepts enum name or numeric value.',
  OutOfStock: 'Optional availability filter. true = unavailable; false = available. Omit for both.',
  IsPublished: 'Optional publication filter. Omit for both published and unpublished products.',
  id: 'Order UUID. This endpoint is not limited to paid orders. An unknown UUID returns HTTP 404.'
};
const accountingPaths = Object.entries(hosted.paths).filter(([path]) => path.startsWith('/api/v1/accounting/'));
assert.equal(accountingPaths.length, 5);
for (const [path, sourcePath] of accountingPaths) {
  collect(sourcePath);
  const item = structuredClone(sourcePath);
  const operation = item.get;
  const [action, description] = definitions[path.slice('/api/v1/accounting'.length)];
  const permission = `accounting.${action.toLowerCase()}`;
  operation.operationId = `Accounting_${action}`;
  operation.description = `${description}\n\nDashboard-only. Requires bearer authentication and the ${permission} dynamic role permission (SuperAdmin bypass applies).`;
  operation.security = [{ Bearer: [] }];
  operation['x-required-permission'] = permission;
  operation['x-api-audience'] = 'dashboard';
  for (const parameter of operation.parameters ?? []) {
    parameter.description = parameterDocs[parameter.name];
    if (parameter.name === 'Currency') { parameter.schema.default = 'IQD'; parameter.allowEmptyValue = true; }
    if (parameter.name === 'Granularity') parameter.schema.default = 0;
    if (parameter.name === 'PageNumber') Object.assign(parameter.schema, { default: 1, minimum: 1 });
    if (parameter.name === 'PageSize') Object.assign(parameter.schema, { default: 25, minimum: 1, maximum: 100 });
  }
  const successSchema = operation.responses['200'].content['application/json'].schema;
  operation.responses['400'] = { description: 'Invalid query value, date range, enum or pagination. isSuccess=false, stateCode=400, data=null, message describes validation failure.', content: { 'application/json': { schema: structuredClone(successSchema) } } };
  operation.responses['401'] = { description: 'Missing or invalid bearer authentication.' };
  operation.responses['403'] = { description: `Authenticated caller lacks ${permission}.` };
  if (action === 'GetOrderDetails') operation.responses['404'] = {
    description: 'Order was not found.', content: { 'application/json': { schema: structuredClone(successSchema), example: { stateCode: 404, isSuccess: false, message: 'Order was not found.', data: null } } }
  };
  document.paths[path] = item;
}
for (const name of dependencies) {
  if (document.components.schemas[name]) assert.deepEqual(document.components.schemas[name], hosted.components.schemas[name], `Conflicting existing schema: ${name}`);
  else document.components.schemas[name] = structuredClone(hosted.components.schemas[name]);
}
assert.deepEqual(document.components.securitySchemes.Bearer, hosted.components.securitySchemes.Bearer);
document.tags ??= [];
if (!document.tags.some(x => x.name === 'Accounting')) document.tags.push({ name: 'Accounting', description: 'Dashboard-only accounting reporting and detailed order inspection.' });
document['x-accounting-contract-source'] = { url: source, retrievedAtUtc: new Date().toISOString(), description: 'Accounting paths and response schemas imported from the deployed dashboard document. Filter defaults, limits, error responses and permission descriptions were supplemented from backend controllers, DTOs and validation logic. Existing app API contracts are preserved.' };

const descriptions = {
  AccountingPeriodDTO: { dateBasis: 'First recorded successful payment transaction per order; orders without this timestamp are excluded from dated reports.', timeZone: 'Fixed UTC+03:00 Baghdad reporting boundaries.' },
  AccountingTotalsDTO: { paidOrders: 'Distinct currently paid orders in the range, counted once per order.', salesOrders: 'Currently paid orders excluding Draft, Cancelled, Rejected and Refunded order statuses.', excludedPaidOrders: 'paidOrders minus salesOrders.', paidOrderValue: 'Sum of stored total amounts for all currently paid orders, including those excluded from sales. Not a bank settlement amount.', grossSales: 'Sum of eligible order subtotals before discounts, tax and delivery.', discounts: 'Product, offer and promotion discounts included once.', netSales: 'Sum of max(0, subtotal - discountAmount) for eligible sales orders.', tax: 'Tax on eligible sales orders, shown separately from net sales.', deliveryCharges: 'Delivery fees on eligible sales orders.', salesOrderValue: 'Sum of stored total amounts for eligible sales orders.', averageSalesOrderValue: 'salesOrderValue / salesOrders, or 0 when no sales orders.', costOfGoodsSold: 'Currently null: historical purchase costs are not recorded.', grossProfit: 'Currently null. Display Unavailable rather than zero.', grossMarginPercent: 'Currently null because gross profit is unavailable.', grossProfitAvailable: 'Currently always false.', grossProfitUnavailableReason: 'Human-readable explanation of the missing historical cost basis.' },
  AccountingInventoryDTO: { productCount: 'Count of all matching nondeleted catalog products across pages, not stock units.', availableProductCount: 'Matching products with outOfStock=false.', outOfStockProductCount: 'Matching products with outOfStock=true.', publishedProductCount: 'Matching products with isPublished=true; independent of availability.', stocktakingAvailable: 'Currently false; physical stocktaking is deferred.' },
  AccountingInventoryItemDTO: { lastModifiedAtUtc: 'Stored product update time, or creation time if never updated; not a verified supplier-sync timestamp.', quantityOnHand: 'Currently null; stock units are not tracked.', countedQuantity: 'Currently null; no physical count records.', stocktakeVariance: 'Currently null; no physical count comparison is available.' },
  DashboardOrderDetailsDTO: { customer: 'Current linked customer contact summary; null if the customer cannot be found.', paidAtUtc: 'First successful payment transaction timestamp, even if subsequently refunded; null when unavailable.', payment: 'Current linked payment selected by paymentId; null if absent or not associated with this order.', payments: 'All payment attempts belonging to this order, including failed and soft-deleted attempts. Not paginated.', paymentTransactions: 'Payment status events for this order, newest first, including soft-deleted events. These are not additional sales. Not paginated.', orderItems: 'Stored line items including marked soft-deleted history; exclude deleted items when comparing with current totals. Each contains safe catalog, subscription and card summaries.', deliveryAddress: 'Current linked delivery address, not an immutable purchase-time snapshot.', offer: 'Current linked offer settings, not a historical pricing snapshot.', promotion: 'Current linked promotion settings, not a historical pricing snapshot.' },
  DashboardOrderProductDTO: { currentPrice: 'Current catalog price. Historical sale unit price is on the order item; this is not cost of goods sold.', platformType: 'Resolved from the current platform or its ancestor chain.' },
  DashboardOrderItemDTO: { unitPrice: 'Stored unit selling price from the order item; independent of current catalog prices.', cards: 'Safe issuance summaries only; no redeemable or encrypted serial codes.' },
  DashboardOrderAddressDTO: { secondaryPhone: 'Maps the stored address secondary phone.', addressText: 'Maps the stored address text.' },
  DashboardOrderPaymentDTO: { providerPaymentId: 'External provider payment identifier. The id property is the local payment UUID.' }
};
for (const name of dependencies) {
  if (before.components.schemas[name] && !accountingSchema(name)) continue;
  const schema = document.components.schemas[name];
  if (schema.properties?.notes) schema.properties.notes.description = 'Fixed explanatory backend strings, not computed metrics, AI output or per-order events.';
  if (schema.properties?.paidOrdersWithoutPaymentDate) schema.properties.paidOrdersWithoutPaymentDate.description = 'Count across all dates for the selected currency of currently paid orders without a successful payment timestamp. Excluded from dated results.';
  if (name.startsWith('PagedListOf')) {
    Object.assign(schema.properties.pageNumber, { description: 'One-based current page.', minimum: 1 });
    Object.assign(schema.properties.pageSize, { description: 'Requested page size.', minimum: 1, maximum: 100 });
    schema.properties.totalCount.description = 'All matching rows before pagination.';
    schema.properties.totalPages.description = 'ceiling(totalCount / pageSize); 0 for no matches.';
  }
  for (const [key, description] of Object.entries(descriptions[name] ?? {})) {
    assert(schema.properties?.[key], `Unknown property ${name}.${key}`);
    schema.properties[key].description = description;
  }
}
// Check the complete document, including pre-existing contracts, for broken local references.
let refs = 0;
function validate(value) {
  if (!value || typeof value !== 'object') return;
  if (value.$ref?.startsWith('#/')) {
    let resolved = document;
    for (const segment of value.$ref.slice(2).split('/')) resolved = resolved?.[segment.replaceAll('~1','/').replaceAll('~0','~')];
    assert(resolved !== undefined, `Unresolved ${value.$ref}`); refs++;
  }
  Object.values(value).forEach(validate);
}
validate(document);
for (const [key, value] of Object.entries(before.paths)) if (!key.startsWith('/api/v1/accounting/')) assert.deepEqual(document.paths[key], value, `Unrelated path changed: ${key}`);
for (const [key, value] of Object.entries(before.components.schemas)) if (!accountingSchema(key)) assert.deepEqual(document.components.schemas[key], value, `Unrelated schema changed: ${key}`);
fs.writeFileSync('.artifacts/accounting-openapi/frontend-before.json', original);
assert.equal(fs.readFileSync(target, 'utf8'), original, 'Frontend file changed concurrently; retry against the latest copy.');
const newline = original.includes('\r\n') ? '\r\n' : '\n';
fs.writeFileSync(target, JSON.stringify(document, null, 2).replaceAll('\n', newline) + (original.endsWith('\n') ? newline : ''));
console.log(JSON.stringify({ target, importedPaths: accountingPaths.map(([p]) => p), newSchemas: [...dependencies].filter(n => !before.components.schemas[n]).length, validatedReferences: refs, existingPathsAndSchemasPreserved: true }, null, 2));
