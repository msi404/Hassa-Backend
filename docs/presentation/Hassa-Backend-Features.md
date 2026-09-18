# Hassa Store — Backend Feature Presentation

Backend capabilities and system overview

Reviewed: 18 September 2026

Feature overview based on the current backend source code. Provider integrations require deployment configuration; this is not a live-service verification.

Open `Hassa-Backend-Features.pptx` for the editable slides or `Hassa-Backend-Features.html` for browser presentation mode. Use the arrow keys to move between slides. The PowerPoint speaker notes contain explanations and source references.

## 1. Hassa Store

Backend capabilities and system overview

## 2. System scope and supported operations

Hassa connects customers, store staff, payment companies, product suppliers, and delivery services.

- **For customers:** Browse, sign in, buy, pay, and access purchases.
- **For store staff:** Manage the catalog, offers, orders, deliveries, and access permissions.
- **For digital purchases:** Issue recharge cards and digital codes, with BeIN activation for eligible purchases.
- **For physical purchases:** Arrange device delivery and support cash collection for eligible orders.

The business logic behind both the customer app and the administration dashboard.

## 3. Customer purchase lifecycle

The backend connects each step and keeps the purchase record available afterwards.

- **01 / Discover:** Search products, explore brands and platforms, and view offers.
- **02 / Choose:** Add products or an offer to the cart, or use instant checkout.
- **03 / Pay:** Use an online payment provider, or cash on delivery when eligible.
- **04 / Receive:** Access digital cards, activate eligible BeIN purchases, or receive a device delivery.

Customers can return to their order history to see purchase details and progress.

## 4. Identity and customer account management

Customers use their phone number to access their account and purchases.

- **Phone verification:** Register and sign in with a one-time code delivered through SMS or WhatsApp.
- **Personal profile:** View and update name, email, gender, birthday, and profile photo.
- **Saved addresses:** Save and retrieve delivery addresses using the store's provinces and regions.
- **Account sessions:** Stay signed in through session renewal and end a session with logout.

Staff also have a password-based authentication flow with verification and password recovery.

## 5. Product catalog and discovery

Products are organized so the app can present a clear, searchable storefront.

- **Different product types:** Digital cards, premium cards, subscriptions, devices, and premium devices.
- **Useful product details:** Arabic and English content fields, images, instructions, prices, taxes, and discounts.
- **Clear organization:** Brands, platform types, and parent and child platforms, with dedicated device and subscription listings.
- **Store-wide search:** Search products, brands, platforms, and active offers, with the closest matches shown first.

Public catalog browsing is supported without requiring a customer to sign in.

## 6. Catalog administration and supplier availability

Staff manage the storefront while the backend checks supplier availability.

- **Product management:** Create, edit, publish, unpublish, and remove products; control display order and purchase limits.
- **Supplier catalogs:** Browse Nojoom and LikeCard products, including LikeCard category listings.
- **Availability checks:** Check supplier availability when reserving items and recheck purchases during checkout.
- **Stock synchronization:** A background process updates availability and unpublishes unavailable products.

Staff decide when to republish products that become available again.

## 7. Cart management and purchase validation

The cart keeps the customer's selections together and applies purchasing rules.

- **Everyday cart actions:** Add products, change quantities, remove items, view the cart, or clear it.
- **Offers in the cart:** Add an eligible product bundle and apply its offer discount.
- **Purchase rules:** Check product availability, quantity limits, and consistent currency within an order.
- **Supplier reservations:** Reserve eligible Nojoom digital items; check live availability for suppliers without reservation support.

The backend checks whether the selected items can be purchased before payment begins.

## 8. Offers, promotions, and storefront content

Staff can run promotions with clear eligibility and usage rules.

- **Product bundles:** Create offers containing products, a discount, an image, and a scheduled start and end.
- **Promo codes:** Offer a fixed discount or a percentage discount, with active dates and an on/off setting.
- **Targeting and limits:** Restrict codes to selected products or platforms, eligible phone numbers, and total or per-customer usage limits.
- **Preview and placement:** Preview a promo discount before checkout and manage storefront banners by location.

Discounts are calculated and validated by the backend.

## 9. Checkout and order creation

Customers can check out their cart or buy a product directly.

- **Cart checkout:** Turn the current cart into an order with the selected payment option.
- **Instant checkout:** Buy a selected product and quantity directly, without first building a cart.
- **Delivery information:** Capture the address, recipient, phone numbers, preferred delivery time, and notes for physical orders.
- **A recorded total:** Calculate and record item prices, discounts, promotion savings, taxes, and delivery charges.

One order record connects the items, payment, delivery, and any subscription activation.

## 10. Online payment processing

Payment integrations connect the order to QiCard, ZainCash, or Tabadul.

- **Start a payment:** Create a payment request and return the provider's payment page when required.
- **Confirm the result:** Receive provider callbacks and verify payment status from the backend.
- **Recover delayed updates:** A background process checks payments even when a provider callback is missed.
- **Keep a payment history:** Record payment status and transaction attempts for staff review.

A return from a payment page is followed by backend verification of the payment result.

## 11. Saved payment method management

Customers can manage supported saved cards for future purchases.

- **Customer controls:** List available saved methods, choose a default, remove a method, and check setup status.
- **QiCard support:** A dedicated save-card flow and payments using a verified saved method.
- **Tabadul support:** Reuse a card reference returned from a real payment when the provider supplies one.
- **Protected references:** Encrypt the provider's saved-card reference; show only safe card details to the app.

Saved-card behavior depends on the payment provider.

## 12. Digital fulfillment and card access

After payment is confirmed, the backend requests the purchased digital items from the supplier.

- **Card issuance:** Purchase and retrieve supported digital cards through Nojoom and LikeCard.
- **Clear progress:** Track whether a card is pending, issued, or failed, and report supported retry options.
- **Customer access:** Show purchased card summaries in order history and let the owner reveal an issued code.
- **Repeat-request protection:** Reuse existing fulfillment records when confirmation is repeated.

Payment status and card issuance status are tracked separately.

## 13. Physical delivery and courier integration

Physical purchases can become delivery requests with customer and address details attached.

- **Delivery setup:** Use the selected address, province, recipient details, delivery preference, and order information.
- **Courier dispatch:** Create a shipment with Boxy and attach its reference to the order.
- **Delivery progress:** Synchronize courier status into the local delivery and order records.
- **Staff visibility:** Review delivery records and manage the provinces and regions used for delivery.

The order keeps payment and delivery information connected.

## 14. Cash-on-delivery eligibility and collection

Eligible Nojoom device orders can be placed without an online payment page.

- **Eligible purchases:** Physical Nojoom devices and premium devices marked as non-subscription products, priced in whole Iraqi dinars.
- **Arrange the delivery:** Confirm the order and arrange the Boxy shipment while the payment remains pending.
- **Record collection:** After delivery, authorized staff record the exact amount and courier receipt reference.
- **Keep the evidence:** Record the staff member, receipt, time, and successful transaction; avoid duplicate collection records.

A delivered package is marked paid only after cash collection is recorded.

## 15. BeIN Connect subscription activation

Eligible premium subscriptions and premium devices can include a BeIN activation step.

- **Activation linked to purchase:** Create an unclaimed subscription record after the order is paid.
- **Customer details:** Collect first name, last name, phone number, and a province from BeIN's list.
- **Verify another phone:** If the activation phone differs from the account phone, verify it with an SMS or WhatsApp code.
- **Resume and review:** Restore pending activations after reopening the app and retain the completed activation details with the order.

Each activation belongs to a specific purchased item and its owner.

## 16. Subscription updates and payment events

The backend offers two ways for connected applications to learn about changes.

- **Live BeIN updates:** An authenticated stream reports changes to the customer's unclaimed subscriptions.
- **Payment notifications:** Send a signed payment-paid event to a configured frontend server.
- **Retry failed delivery:** Store payment events in the database and retry sending them after temporary failures.
- **Refresh the right account:** The receiving application can use the event to refresh the affected customer's purchases.

Applications can respond to payment and activation changes without a manual page refresh.

## 17. Store administration and access control

Permission-controlled APIs provide the operations behind an administration dashboard.

- **Store content:** Manage products, brands, platforms, platform types, offers, promotions, and banners.
- **Orders and money:** Search and filter orders, update supported order states, inspect payments and transactions, and record cash collection.
- **Locations and media:** Manage delivery records and locations; upload images and PDF attachments, and list or remove stored assets.
- **Staff access:** Create roles and permissions, assign or remove access, and control which actions each role can perform.

Store operations are available through dedicated dashboard APIs.

## 18. Account and transaction safeguards

The backend checks identity, ownership, permissions, and incoming data.

- **Private customer records:** Check ownership before returning personal orders, saved payment methods, card codes, and BeIN subscriptions.
- **Controlled staff actions:** Check current roles and action permissions; removed roles stop granting access.
- **Protected sessions:** Rotate session-renewal tokens, detect reuse, revoke sessions on logout, and limit verification attempts.
- **Safer inputs and files:** Validate requests, limit sensitive request rates, and check upload size, type, content, and file paths.

Access checks are enforced in the backend, independently of what the interface displays.

## 19. External service integrations

Hassa coordinates the external services needed to complete a purchase.

- **Nojoom + LikeCard:** Supplier catalogs, availability checks, and supported digital-card purchases.
- **QiCard + ZainCash + Tabadul:** Online payment initiation and verification, with provider-specific saved-card support.
- **Boxy + BeIN Connect:** Physical device delivery and eligible subscription activation.
- **SMS + WhatsApp:** Delivery of one-time verification codes for account and activation flows.

Each integration uses backend configuration and its own provider rules.

## 20. Background processing and synchronization

Configurable background processes handle recurring operational tasks.

- **Product availability:** Refresh supplier availability and hide products that cannot currently be fulfilled.
- **Payment checks:** Recheck online payments and bring the local record up to date.
- **Delivery checks:** Refresh Boxy delivery progress and update the connected order.
- **Events and activity:** Retry payment notifications and optionally send batches of authenticated user activity to an external logging service.

Background processes can be configured or disabled for the deployment environment.

## 21. Technical foundation and delivery tooling

The repository includes the supporting tools needed to maintain and connect the backend.

- **Documented APIs:** Separate interactive API documentation for the customer app and administration dashboard.
- **Versioned interfaces:** Versioned API routes, with compatibility handling for older unversioned URLs.
- **Automated test suites:** Tests cover selected payment, cash, BeIN, authentication, authorization, and API behaviors; browser-based API tests are also included.
- **Deployment tooling:** Database migrations, container files, environment-based configuration, and automated deployment workflows.

The technical foundation uses ASP.NET Core on .NET 10 with PostgreSQL.

## 22. Capability summary and operational dependencies

The current backend brings the main customer and staff workflows into one system.

- **Shopping and accounts:** Customer access, profiles, addresses, catalog discovery, offers, cart, and checkout.
- **Payment and fulfillment:** Online payments, supported saved cards, digital issuance, device delivery, and cash collection.
- **Subscriptions and updates:** BeIN activation, phone verification, recoverable activation state, and live subscription updates.
- **Operations and maintenance:** Administration, permissions, media, background checks, API documentation, tests, and deployment tooling.

Live operation depends on provider setup, enabled jobs, and the connected app or dashboard.

## Presenter notes and source references

### Slide 2: System scope and supported operations

This presentation describes implemented backend capabilities. It does not claim that a customer app or dashboard interface was built in this repository, or that every external provider has been verified in production.

- [Hassa_Backend/Program.cs](../../Hassa_Backend/Program.cs)
- [Hassa_Backend/Controllers/CheckoutController.cs](../../Hassa_Backend/Controllers/CheckoutController.cs)
- [Hassa_Backend/Services/Fulfillment/FulfillmentService.cs](../../Hassa_Backend/Services/Fulfillment/FulfillmentService.cs)

### Slide 3: Customer purchase lifecycle

Digital fulfillment follows payment confirmation. Eligible cash orders can be dispatched while payment remains pending; staff record collection separately. BeIN activation requires confirmed payment.

- [Hassa_Backend/Controllers/CartController.cs](../../Hassa_Backend/Controllers/CartController.cs)
- [Hassa_Backend/Controllers/CheckoutController.cs](../../Hassa_Backend/Controllers/CheckoutController.cs)
- [Hassa_Backend/Controllers/OrdersController.cs](../../Hassa_Backend/Controllers/OrdersController.cs)

### Slide 4: Identity and customer account management

Customer registration verifies the phone code before creating the account. Profile editing does not include changing the account phone number. Address management has both customer-owned endpoints and permission-controlled administration endpoints.

- [Hassa_Backend/Services/Auth/CustomerAuth.cs](../../Hassa_Backend/Services/Auth/CustomerAuth.cs)
- [Hassa_Backend/Controllers/AuthController.cs](../../Hassa_Backend/Controllers/AuthController.cs)
- [Hassa_Backend/Services/Auth/ProfileService.cs](../../Hassa_Backend/Services/Auth/ProfileService.cs)
- [Hassa_Backend/Controllers/ClientAddressesController.cs](../../Hassa_Backend/Controllers/ClientAddressesController.cs)
- [Hassa_Backend/Services/Auth/TokenService.cs](../../Hassa_Backend/Services/Auth/TokenService.cs)

### Slide 5: Product catalog and discovery

Bilingual fields support localized content; this is not a claim that every response or interface is translated. Search is limited to public catalog information and excludes private customer and dashboard records. Lists support paging and relevant filters or sorting.

- [Hassa_Backend/Models/Entities/Store/Product.cs](../../Hassa_Backend/Models/Entities/Store/Product.cs)
- [Hassa_Backend/Models/Enums/ProductEnum.cs](../../Hassa_Backend/Models/Enums/ProductEnum.cs)
- [Hassa_Backend/Controllers/PlatformsController.cs](../../Hassa_Backend/Controllers/PlatformsController.cs)
- [Hassa_Backend/Services/SearchService.cs](../../Hassa_Backend/Services/SearchService.cs)
- [Hassa_Backend/Controllers/PublicReadCrudControllerBase.cs](../../Hassa_Backend/Controllers/PublicReadCrudControllerBase.cs)

### Slide 6: Catalog administration and supplier availability

Catalog integration does not mean a full automatic supplier catalog import. Supplier product identifiers are linked to local products. The Nojoom administration integration also exposes supplier wallet balance, transactions, card holds, and purchases; this is a merchant supplier balance, not a customer wallet.

- [Hassa_Backend/Controllers/ProductsController.cs](../../Hassa_Backend/Controllers/ProductsController.cs)
- [Hassa_Backend/Controllers/CatalogController.cs](../../Hassa_Backend/Controllers/CatalogController.cs)
- [Hassa_Backend/Controllers/CardsController.cs](../../Hassa_Backend/Controllers/CardsController.cs)
- [Hassa_Backend/Services/CartReservationService.cs](../../Hassa_Backend/Services/CartReservationService.cs)
- [Hassa_Backend/Services/BackgroundJobs/ProductStatusSyncService.cs](../../Hassa_Backend/Services/BackgroundJobs/ProductStatusSyncService.cs)

### Slide 7: Cart management and purchase validation

Nojoom holds are provider-managed and may expire. Reservation support varies by supplier. Offer availability and constituent products are validated; this is not a guarantee that suppliers can never change stock during checkout.

- [Hassa_Backend/Controllers/CartController.cs](../../Hassa_Backend/Controllers/CartController.cs)
- [Hassa_Backend/Services/CartService.cs](../../Hassa_Backend/Services/CartService.cs)
- [Hassa_Backend/Services/CartReservationService.cs](../../Hassa_Backend/Services/CartReservationService.cs)
- [Hassa_Backend/Services/OfferAvailability.cs](../../Hassa_Backend/Services/OfferAvailability.cs)

### Slide 8: Offers, promotions, and storefront content

Promotion contexts define product/platform targeting and optional phone-number eligibility. Context records can be inspected through dashboard endpoints. Banners contain bilingual title/description fields and an image. No campaign analytics or automated audience segmentation is claimed.

- [Hassa_Backend/Services/PromotionService.cs](../../Hassa_Backend/Services/PromotionService.cs)
- [Hassa_Backend/Controllers/ContextsController.cs](../../Hassa_Backend/Controllers/ContextsController.cs)
- [Hassa_Backend/Controllers/OffersController.cs](../../Hassa_Backend/Controllers/OffersController.cs)
- [Hassa_Backend/Controllers/CheckoutController.cs](../../Hassa_Backend/Controllers/CheckoutController.cs)
- [Hassa_Backend/Models/Entities/Store/Banner.cs](../../Hassa_Backend/Models/Entities/Store/Banner.cs)

### Slide 9: Checkout and order creation

Checkout validates address ownership and relevant product, promotion, and payment rules. The stored total is used by subsequent payment and cash collection flows. Currency support also depends on the selected payment provider.

- [Hassa_Backend/Controllers/CheckoutController.cs](../../Hassa_Backend/Controllers/CheckoutController.cs)
- [Hassa_Backend/Services/CheckoutService.cs](../../Hassa_Backend/Services/CheckoutService.cs)
- [Hassa_Backend/Models/DTOs/Core/OrderDTO.cs](../../Hassa_Backend/Models/DTOs/Core/OrderDTO.cs)

### Slide 10: Online payment processing

Provider integrations are implemented in code; this presentation does not verify live merchant credentials, enabled payment methods, or production settlement. Cash on delivery is a separate local payment flow.

- [Hassa_Backend/Controllers/PaymentGatewayController.cs](../../Hassa_Backend/Controllers/PaymentGatewayController.cs)
- [Hassa_Backend/Services/Payments/QiCardGateway.cs](../../Hassa_Backend/Services/Payments/QiCardGateway.cs)
- [Hassa_Backend/Services/Payments/ZainCashGateway.cs](../../Hassa_Backend/Services/Payments/ZainCashGateway.cs)
- [Hassa_Backend/Services/Payments/TabadulGateway.cs](../../Hassa_Backend/Services/Payments/TabadulGateway.cs)
- [Hassa_Backend/Services/BackgroundJobs/PaymentReconciliationService.cs](../../Hassa_Backend/Services/BackgroundJobs/PaymentReconciliationService.cs)
- [Hassa_Backend/Controllers/PaymentTransactionsController.cs](../../Hassa_Backend/Controllers/PaymentTransactionsController.cs)

### Slide 11: Saved payment method management

Tabadul does not support standalone card setup here; a saved reference may be created during a paid order, and reuse still redirects to a hosted page for CVC. ZainCash has no saved-card flow in this implementation. Expired or inactive saved methods are excluded from usable methods. Do not describe this as universal one-click payment.

- [Hassa_Backend/Controllers/UserPaymentMethodsController.cs](../../Hassa_Backend/Controllers/UserPaymentMethodsController.cs)
- [Hassa_Backend/Services/Payments/UserPaymentMethodService.cs](../../Hassa_Backend/Services/Payments/UserPaymentMethodService.cs)
- [Hassa_Backend/Services/Payments/QiCardGateway.cs](../../Hassa_Backend/Services/Payments/QiCardGateway.cs)
- [Hassa_Backend/Services/Payments/TabadulGateway.cs](../../Hassa_Backend/Services/Payments/TabadulGateway.cs)

### Slide 12: Digital fulfillment and card access

Card codes are kept out of ordinary order-history summaries; the reveal operation checks ownership. New Nojoom code storage uses data protection, and LikeCard serial handling uses the provider encryption flow. Supplier failures can still require a retry or support; do not promise instant success for every purchase.

- [Hassa_Backend/Services/Fulfillment/FulfillmentService.cs](../../Hassa_Backend/Services/Fulfillment/FulfillmentService.cs)
- [Hassa_Backend/Controllers/OrdersController.cs](../../Hassa_Backend/Controllers/OrdersController.cs)
- [Hassa_Backend/Services/LikeCard/LikeCardService.cs](../../Hassa_Backend/Services/LikeCard/LikeCardService.cs)
- [Hassa_Backend/Services/CardsService.cs](../../Hassa_Backend/Services/CardsService.cs)

### Slide 13: Physical delivery and courier integration

The Boxy integration needs merchant configuration and valid province mappings. Delivery synchronization is configurable. Courier status tracking is supported; live driver location or map tracking is not claimed.

- [Hassa_Backend/Services/Delivery/BoxyDeliveryDispatchService.cs](../../Hassa_Backend/Services/Delivery/BoxyDeliveryDispatchService.cs)
- [Hassa_Backend/Services/Delivery/BoxyClient.cs](../../Hassa_Backend/Services/Delivery/BoxyClient.cs)
- [Hassa_Backend/Services/BackgroundJobs/BoxyDeliverySyncService.cs](../../Hassa_Backend/Services/BackgroundJobs/BoxyDeliverySyncService.cs)
- [Hassa_Backend/Controllers/DeliveriesController.cs](../../Hassa_Backend/Controllers/DeliveriesController.cs)
- [Hassa_Backend/Controllers/ProvincesController.cs](../../Hassa_Backend/Controllers/ProvincesController.cs)
- [Hassa_Backend/Controllers/RegionsController.cs](../../Hassa_Backend/Controllers/RegionsController.cs)

### Slide 14: Cash-on-delivery eligibility and collection

Digital cards, subscription products, mixed physical/digital carts, and saved-card options are not eligible for cash checkout. Premium devices may carry a separate BeIN entitlement that becomes available after payment. Repeated collection reuses the paid result without adding another successful transaction. Dispatch includes an existing-shipment lookup, but remote courier calls are not an absolute exactly-once guarantee.

- [docs/cash-on-delivery.md](../../docs/cash-on-delivery.md)
- [Hassa_Backend/Services/Payments/CashOnDeliveryPolicy.cs](../../Hassa_Backend/Services/Payments/CashOnDeliveryPolicy.cs)
- [Hassa_Backend/Services/Payments/CashCollectionService.cs](../../Hassa_Backend/Services/Payments/CashCollectionService.cs)
- [Hassa_Backend/Services/BeinConnect/BeinConnectSubscriptionFactory.cs](../../Hassa_Backend/Services/BeinConnect/BeinConnectSubscriptionFactory.cs)

### Slide 15: BeIN Connect subscription activation

Eligibility is defined in BeinConnectSubscriptionFactory: a configured premium plan plus DevicePremium, or CardPremium with IsSubscription. Activation also validates quantity and ownership. Repeated activation requests reuse the claimed result. Phone proof is time-limited and bound to the user, order item, and normalized Iraqi phone number. Cash-paid entitlements become available only after collection is recorded.

- [Hassa_Backend/Services/BeinConnect/BeinConnectSubscriptionFactory.cs](../../Hassa_Backend/Services/BeinConnect/BeinConnectSubscriptionFactory.cs)
- [Hassa_Backend/Services/BeinConnect/BeinConnectService.cs](../../Hassa_Backend/Services/BeinConnect/BeinConnectService.cs)
- [Hassa_Backend/Services/BeinConnect/BeinPhoneVerificationService.cs](../../Hassa_Backend/Services/BeinConnect/BeinPhoneVerificationService.cs)
- [Hassa_Backend/Controllers/BeinController.cs](../../Hassa_Backend/Controllers/BeinController.cs)
- [docs/bein-connect-client-api.md](../../docs/bein-connect-client-api.md)

### Slide 16: Subscription updates and payment events

The BeIN stream checks cached state periodically and emits only changes; it is not a general order-notification system. The payment webhook is optional, disabled by default, and delivered at least once: the receiver must deduplicate events. A frontend receiver or push-notification implementation is outside this backend feature. Paid events survive backend restarts.

- [Hassa_Backend/Extensions/SSEExtensions.cs](../../Hassa_Backend/Extensions/SSEExtensions.cs)
- [Hassa_Backend/Services/BeinConnect/BeinUnclaimedSubscriptionsCache.cs](../../Hassa_Backend/Services/BeinConnect/BeinUnclaimedSubscriptionsCache.cs)
- [Hassa_Backend/Services/Payments/PaymentPaidWebhookOutbox.cs](../../Hassa_Backend/Services/Payments/PaymentPaidWebhookOutbox.cs)
- [Hassa_Backend/Services/Payments/PaymentPaidWebhookDispatcher.cs](../../Hassa_Backend/Services/Payments/PaymentPaidWebhookDispatcher.cs)
- [docs/payment-paid-webhook.md](../../docs/payment-paid-webhook.md)

### Slide 17: Store administration and access control

Order states include pending, processing, confirmed, sent, delivered, cancelled, rejected, and refunded. A refunded status is not evidence of an automatic gateway refund feature. Generic management lists support pagination, search, sorting, filters, and field selection where implemented. Generic deletion uses soft deletion; deleting an uploaded asset is a separate file operation. No revenue analytics dashboard is claimed.

- [Hassa_Backend/Controllers/CrudControllerBase.cs](../../Hassa_Backend/Controllers/CrudControllerBase.cs)
- [Hassa_Backend/Controllers/OrdersController.cs](../../Hassa_Backend/Controllers/OrdersController.cs)
- [Hassa_Backend/Controllers/PaymentsController.cs](../../Hassa_Backend/Controllers/PaymentsController.cs)
- [Hassa_Backend/Controllers/PaymentTransactionsController.cs](../../Hassa_Backend/Controllers/PaymentTransactionsController.cs)
- [Hassa_Backend/Controllers/UploadController.cs](../../Hassa_Backend/Controllers/UploadController.cs)
- [Hassa_Backend/Controllers/AttachmentsController.cs](../../Hassa_Backend/Controllers/AttachmentsController.cs)
- [Hassa_Backend/Controllers/RolePermissionController.cs](../../Hassa_Backend/Controllers/RolePermissionController.cs)

### Slide 18: Account and transaction safeguards

These are implemented safeguards, not a security certification or a guarantee of no vulnerabilities. Upload limits are 5 MB for the validated image/PDF flows. Sensitive provider credentials remain server-side; saved payment references are encrypted. HTTPS/proxy handling and security headers are also configured.

- [Hassa_Backend/ActionFilters/DynamicAuthActionFilter.cs](../../Hassa_Backend/ActionFilters/DynamicAuthActionFilter.cs)
- [Hassa_Backend/Extensions/AppServiceExtentions.cs](../../Hassa_Backend/Extensions/AppServiceExtentions.cs)
- [Hassa_Backend/Services/Auth/TokenService.cs](../../Hassa_Backend/Services/Auth/TokenService.cs)
- [Hassa_Backend/Services/Auth/OTPService.cs](../../Hassa_Backend/Services/Auth/OTPService.cs)
- [Hassa_Backend/Services/UploadSecurity.cs](../../Hassa_Backend/Services/UploadSecurity.cs)
- [Hassa_Backend/Program.cs](../../Hassa_Backend/Program.cs)

### Slide 19: External service integrations

The Nojoom management API includes supplier wallet balance and transaction lookup. Provider setup, credentials, availability, supported currencies, and merchant permissions determine live behavior. This overview does not establish external service uptime or production readiness.

- [Hassa_Backend/Services/Catalog/NojoomCatalogProvider.cs](../../Hassa_Backend/Services/Catalog/NojoomCatalogProvider.cs)
- [Hassa_Backend/Services/Catalog/LikeCardCatalogProvider.cs](../../Hassa_Backend/Services/Catalog/LikeCardCatalogProvider.cs)
- [Hassa_Backend/Services/Payments/IPaymentGatewayFactory.cs](../../Hassa_Backend/Services/Payments/IPaymentGatewayFactory.cs)
- [Hassa_Backend/Services/Delivery/BoxyClient.cs](../../Hassa_Backend/Services/Delivery/BoxyClient.cs)
- [Hassa_Backend/Services/BeinConnect/BeinConnectClient.cs](../../Hassa_Backend/Services/BeinConnect/BeinConnectClient.cs)
- [Hassa_Backend/Services/SmsService.cs](../../Hassa_Backend/Services/SmsService.cs)
- [Hassa_Backend/Services/WhatsAppService.cs](../../Hassa_Backend/Services/WhatsAppService.cs)

### Slide 20: Background processing and synchronization

Payment webhook delivery and activity logging have their own enablement settings. Activity logs use an in-memory queue and are not a durable financial audit ledger. Test environments can disable background jobs to avoid contacting live providers.

- [Hassa_Backend/Services/BackgroundJobs/ProductStatusSyncService.cs](../../Hassa_Backend/Services/BackgroundJobs/ProductStatusSyncService.cs)
- [Hassa_Backend/Services/BackgroundJobs/PaymentReconciliationService.cs](../../Hassa_Backend/Services/BackgroundJobs/PaymentReconciliationService.cs)
- [Hassa_Backend/Services/BackgroundJobs/BoxyDeliverySyncService.cs](../../Hassa_Backend/Services/BackgroundJobs/BoxyDeliverySyncService.cs)
- [Hassa_Backend/Services/BackgroundJobs/PaymentPaidWebhookPublisher.cs](../../Hassa_Backend/Services/BackgroundJobs/PaymentPaidWebhookPublisher.cs)
- [Hassa_Backend/Services/ActivityLogging/UserActivityLogPublisher.cs](../../Hassa_Backend/Services/ActivityLogging/UserActivityLogPublisher.cs)
- [Hassa_Backend/Extensions/AppServiceExtentions.cs](../../Hassa_Backend/Extensions/AppServiceExtentions.cs)

### Slide 21: Technical foundation and delivery tooling

Test presence is confirmed from source. Backend test suites and live integrations were not run for this presentation. The current deployment workflow builds and publishes but does not run the test suite as a deployment gate. Standard response envelopes, validation, exception handling, and soft deletion support consistency across APIs.

- [Hassa_Backend/Hassa_Backend.csproj](../../Hassa_Backend/Hassa_Backend.csproj)
- [Hassa_Backend/Extensions/AppServiceExtentions.cs](../../Hassa_Backend/Extensions/AppServiceExtentions.cs)
- [Hassa_Backend/Program.cs](../../Hassa_Backend/Program.cs)
- [Hassa_Backend.Tests/Hassa_Backend.Tests.csproj](../../Hassa_Backend.Tests/Hassa_Backend.Tests.csproj)
- [e2e/tests/api-smoke.spec.ts](../../e2e/tests/api-smoke.spec.ts)
- [e2e/tests/dashboard-crud.spec.ts](../../e2e/tests/dashboard-crud.spec.ts)
- [.github/workflows/deploy.yml](../../.github/workflows/deploy.yml)
- [Hassa_Backend/Dockerfile](../../Hassa_Backend/Dockerfile)

### Slide 22: Capability summary and operational dependencies

Scope: current repository at review time, including the existing workspace state. This is a presentation of implemented capabilities, not a historical claim about which developer authored each feature. It does not claim a finished frontend, automatic refunds, customer wallet balances, recurring subscription billing, or production validation.

- [Hassa_Backend/Controllers](../../Hassa_Backend/Controllers)
- [Hassa_Backend/Services](../../Hassa_Backend/Services)
- [Hassa_Backend/Extensions/SSEExtensions.cs](../../Hassa_Backend/Extensions/SSEExtensions.cs)
- [docs/cash-on-delivery.md](../../docs/cash-on-delivery.md)
- [docs/bein-connect-client-api.md](../../docs/bein-connect-client-api.md)
- [docs/payment-paid-webhook.md](../../docs/payment-paid-webhook.md)
