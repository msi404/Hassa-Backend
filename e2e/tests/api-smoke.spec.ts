import { createHmac } from 'node:crypto';
import { expect, request, test, type APIRequestContext, type APIResponse } from '@playwright/test';

type ApiEnvelope<T> = {
  stateCode: number;
  isSuccess: boolean;
  message?: string;
  data: T;
};

type Paged<T> = {
  items: T[];
  totalCount: number;
};

type Product = {
  id: string;
  titleEn: string;
  source: number;
  productType: number;
};

type SearchResult = {
  entityType: string;
  id: string;
  title: string;
  subtitle?: string;
  imagePath?: string;
};

type CartItem = {
  id: string;
  quantity: number;
};

type Cart = {
  orderItems: CartItem[];
  promotionId: string | null;
  subtotal: number;
  discountAmount: number;
  promotionDiscountAmount: number;
  taxAmount: number;
  totalAmount: number;
};

type PromotionPreview = {
  promotionId: string;
  promoCode: string;
  subtotal: number;
  existingDiscountAmount: number;
  promotionDiscountAmount: number;
  taxAmount: number;
  totalAmount: number;
};

const baseURL = 'http://127.0.0.1:5192';
const fixtureProductTitle = 'E2E Test Product';
const fixtureDeviceTitle = 'E2E Test Device';
const fixtureNojoomSubscriptionTitle = 'E2E Nojoom Subscription';
const testJwtSecret = 'e2e-only-jwt-secret-0123456789-abcdefghijklmnopqrstuvwxyz-ABCDEFGHIJKLMNOPQRSTUVWXYZ-0123456789';

function base64Url(value: string) {
  return Buffer.from(value).toString('base64url');
}

function tokenForDeletedUser() {
  const now = Math.floor(Date.now() / 1_000);
  const header = base64Url(JSON.stringify({ alg: 'HS512', typ: 'JWT' }));
  const payload = base64Url(JSON.stringify({
    iss: 'store.hassa.net',
    exp: now + 60,
    'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': '00000000-0000-0000-0000-000000000001',
    'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'User'
  }));
  const signature = createHmac('sha512', testJwtSecret).update(`${header}.${payload}`).digest('base64url');
  return `${header}.${payload}.${signature}`;
}

async function body<T>(response: APIResponse) {
  return (await response.json()) as ApiEnvelope<T>;
}

// Password alone no longer logs anyone in - /api/Auth/login now always responds 222 with the
// phone number to verify, and only /api/Auth/verify-otp returns tokens. The Testing environment
// (set by playwright.config.ts's webServer) short-circuits OTP delivery to this fixed code.
const TestingOtpCode = '000000';

async function loginViaOtp(anonymous: APIRequestContext, username: string, password: string): Promise<string> {
  const loginResponse = await anonymous.post('/api/Auth/login', { data: { username, password } });
  expect(loginResponse.status()).toBe(222);
  const loginEnvelope = await body<null>(loginResponse);

  const verifyResponse = await anonymous.post('/api/Auth/verify-otp', {
    data: { phoneNumber: loginEnvelope.message, otpCode: TestingOtpCode }
  });
  expect(verifyResponse.status()).toBe(200);
  const verifyEnvelope = await body<{ token: string }>(verifyResponse);
  expect(verifyEnvelope.isSuccess).toBe(true);
  expect(verifyEnvelope.data.token).not.toBe('');
  return verifyEnvelope.data.token;
}

async function login(): Promise<APIRequestContext> {
  const anonymous = await request.newContext({ baseURL });
  const token = await loginViaOtp(anonymous, 'e2e.customer', 'E2eCustomer!123');
  await anonymous.dispose();

  return request.newContext({
    baseURL,
    extraHTTPHeaders: { Authorization: `Bearer ${token}` }
  });
}

async function adminLogin(): Promise<APIRequestContext> {
  const anonymous = await request.newContext({ baseURL });
  const token = await loginViaOtp(anonymous, 'e2e.admin', 'E2eAdmin!12345');
  await anonymous.dispose();
  return request.newContext({
    baseURL,
    extraHTTPHeaders: { Authorization: `Bearer ${token}` }
  });
}

async function clearCart(api: APIRequestContext) {
  const current = await api.get('/api/Cart');
  expect(current.status()).toBe(200);
  const currentEnvelope = await body<Cart | null>(current);
  if (currentEnvelope.data === null) return;

  const response = await api.delete('/api/Cart');
  expect(response.status()).toBe(200);
}

test.describe('Hassa customer API smoke tests', () => {
  test('public API exposes the OpenAPI contract and seeded catalog/location data', async () => {
    const api = await request.newContext({ baseURL });

    const openApi = await api.get('/openapi/app.json');
    expect(openApi.status()).toBe(200);
    const openApiDocument = await openApi.json();
    expect(openApiDocument).toMatchObject({
      info: expect.objectContaining({ title: 'Hassa App API' })
    });

    const products = await api.get('/api/Products');
    expect(products.status()).toBe(200);
    const productEnvelope = await body<Paged<Product>>(products);
    expect(productEnvelope.isSuccess).toBe(true);
    expect(productEnvelope.data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ titleEn: fixtureProductTitle })])
    );

    const provinces = await api.get('/api/Provinces');
    expect(provinces.status()).toBe(200);
    const provinceEnvelope = await body<Paged<{ regions: unknown[] }>>(provinces);
    expect(provinceEnvelope.isSuccess).toBe(true);
    expect(provinceEnvelope.data.totalCount).toBeGreaterThan(0);
    expect(provinceEnvelope.data.items.some((province) => province.regions.length > 0)).toBe(true);

    await api.dispose();
  });

  test('checkout request accepts promo code without exposing promotion ID', async () => {
    const api = await request.newContext({ baseURL });
    const openApi = await api.get('/openapi/app.json');
    expect(openApi.status()).toBe(200);

    const properties = (await openApi.json()).components.schemas.CheckoutRequest.properties;
    expect(properties).toHaveProperty('promoCode');
    expect(properties).not.toHaveProperty('promotionId');

    await api.dispose();
  });

  test('payment-method API exposes authenticated setup recovery routes', async () => {
    const publicApi = await request.newContext({ baseURL });
    const openApi = await publicApi.get('/openapi/app.json');
    expect(openApi.status()).toBe(200);
    const paths = (await openApi.json()).paths;
    expect(paths).toHaveProperty('/api/UserPaymentMethods/{id}/status');
    expect(paths).toHaveProperty('/api/UserPaymentMethods/{id}/verify');

    const tokenize = await publicApi.post('/api/UserPaymentMethods/tokenize', {
      data: { provider: 1, returnUrl: 'not-a-valid-return-url' }
    });
    expect(tokenize.status()).toBe(401);
    const status = await publicApi.get('/api/UserPaymentMethods/00000000-0000-0000-0000-000000000099/status');
    expect(status.status()).toBe(401);
    const verify = await publicApi.post('/api/UserPaymentMethods/00000000-0000-0000-0000-000000000099/verify');
    expect(verify.status()).toBe(401);
    await publicApi.dispose();
  });

  test('customer can create an address without supplying a user ID', async () => {
    const publicApi = await request.newContext({ baseURL });
    const openApi = await publicApi.get('/openapi/app.json');
    expect(openApi.status()).toBe(200);
    const openApiDocument = await openApi.json();
    expect(openApiDocument.paths).toHaveProperty('/api/ClientAddresses/my-addresses');
    const properties = openApiDocument.components.schemas.CreateMyAddressRequest.properties;
    expect(properties).toHaveProperty('regionId');
    expect(properties).not.toHaveProperty('userId');

    const anonymousCreate = await publicApi.post('/api/ClientAddresses/my-addresses', {
      data: {
        seconderyPhone: '7700000000',
        adressText: 'Anonymous address',
        addressPoint: 'Test point',
        receiveTime: '10:30:00',
        lat: 33.3152,
        lng: 44.3661,
        regionId: '00000000-0000-0000-0000-000000000000'
      }
    });
    expect(anonymousCreate.status()).toBe(401);

    const provinces = await publicApi.get('/api/Provinces?pageSize=100');
    expect(provinces.status()).toBe(200);
    const provincePage = await body<Paged<{ regions: { id: string }[] }>>(provinces);
    const regionId = provincePage.data.items.flatMap((province) => province.regions)[0]?.id;
    expect(regionId).toBeDefined();
    await publicApi.dispose();

    const api = await login();
    const addressText = `E2E address ${Date.now()}`;
    const created = await api.post('/api/ClientAddresses/my-addresses', {
      data: {
        seconderyPhone: '7700000000',
        adressText: addressText,
        addressPoint: 'Near the test landmark',
        receiveTime: '10:30:00',
        lat: 33.3152,
        lng: 44.3661,
        regionId
      }
    });
    expect(created.status()).toBe(201);
    const createdAddress = await body<{ id: string; userId: string; adressText: string; regionId: string }>(created);
    expect(createdAddress.data).toMatchObject({ adressText: addressText, regionId });
    expect(createdAddress.data.userId).not.toBe('00000000-0000-0000-0000-000000000000');

    const mine = await api.get('/api/ClientAddresses/my-addresses');
    expect(mine.status()).toBe(200);
    expect((await body<{ id: string; adressText: string }[]>(mine)).data).toEqual(
      expect.arrayContaining([expect.objectContaining({ id: createdAddress.data.id, adressText: addressText })])
    );
    await api.dispose();
  });

  test('cart routes require a valid bearer token', async () => {
    const api = await request.newContext({ baseURL });
    const response = await api.get('/api/Cart');
    expect(response.status()).toBe(401);
    await api.dispose();
  });

  test('a token for a deleted user returns 401 instead of causing a cart write failure', async () => {
    const publicApi = await request.newContext({ baseURL });
    const products = await publicApi.get('/api/Products');
    expect(products.status()).toBe(200);
    const product = (await body<Paged<Product>>(products)).data.items.find((item) => item.titleEn === fixtureProductTitle);
    expect(product).toBeDefined();
    await publicApi.dispose();

    const api = await request.newContext({
      baseURL,
      extraHTTPHeaders: { Authorization: `Bearer ${tokenForDeletedUser()}` }
    });
    const response = await api.post('/api/Cart/items', { data: { productId: product!.id, quantity: 1 } });
    expect(response.status()).toBe(401);
    expect(await body<unknown>(response)).toMatchObject({
      isSuccess: false,
      stateCode: 401,
      message: 'Your session is no longer valid. Please sign in again.'
    });
    await api.dispose();
  });

  test('payment initiation and verification routes require a valid bearer token', async () => {
    const api = await request.newContext({ baseURL });

    const initiated = await api.post('/api/payments/initiate', {
      data: { orderId: '00000000-0000-0000-0000-000000000000', provider: 1 }
    });
    expect(initiated.status()).toBe(401);

    const verified = await api.get('/api/payments/00000000-0000-0000-0000-000000000000/verify');
    expect(verified.status()).toBe(401);
    await api.dispose();
  });

  test('customer can manage a cart and receives standard validation failures', async () => {
    const api = await login();
    await clearCart(api);

    const invalid = await api.post('/api/Cart/items', {
      data: { productId: '00000000-0000-0000-0000-000000000000', quantity: 0 }
    });
    expect(invalid.status()).toBe(400);
    const invalidEnvelope = await body<unknown>(invalid);
    expect(invalidEnvelope.isSuccess).toBe(false);
    expect(invalidEnvelope.stateCode).toBe(400);

    const brands = await api.get('/api/Brands');
    expect(brands.status()).toBe(200);
    const brandId = (await body<Paged<{ id: string }>>(brands)).data.items[0].id;

    const wrongEntityId = await api.post('/api/Cart/items', {
      data: { productId: brandId, quantity: 1 }
    });
    expect(wrongEntityId.status()).toBe(404);
    expect(await body<unknown>(wrongEntityId)).toMatchObject({
      isSuccess: false,
      stateCode: 404,
      message: `Product '${brandId}' was not found.`
    });

    const products = await api.get('/api/Products');
    const productEnvelope = await body<Paged<Product>>(products);
    const product = productEnvelope.data.items.find((item) => item.titleEn === fixtureProductTitle);
    expect(product).toBeDefined();

    const overLimit = await api.post('/api/Cart/items', { data: { productId: product!.id, quantity: 11 } });
    expect(overLimit.status()).toBe(400);
    expect(await body<unknown>(overLimit)).toMatchObject({
      isSuccess: false,
      stateCode: 400,
      message: `The maximum quantity allowed for product '${product!.id}' is 10.`
    });

    const added = await api.post('/api/Cart/items', { data: { productId: product!.id, quantity: 2 } });
    expect(added.status()).toBe(200);
    const addedCart = await body<Cart>(added);
    expect(addedCart.data.orderItems).toHaveLength(1);
    expect(addedCart.data.orderItems[0]).toMatchObject({ quantity: 2 });
    expect(addedCart.data).toMatchObject({ subtotal: 2000, discountAmount: 200, taxAmount: 100, totalAmount: 1900 });

    const itemId = addedCart.data.orderItems[0].id;
    const updated = await api.put(`/api/Cart/items/${itemId}`, { data: { quantity: 3 } });
    expect(updated.status()).toBe(200);
    const updatedCart = await body<Cart>(updated);
    expect(updatedCart.data.orderItems[0].quantity).toBe(3);
    expect(updatedCart.data.totalAmount).toBe(2850);

    const removed = await api.delete(`/api/Cart/items/${itemId}`);
    expect(removed.status()).toBe(200);
    const removedCart = await body<Cart | null>(removed);
    expect(removedCart.data).toBeNull();

    const emptyCart = await api.get('/api/Cart');
    expect(emptyCart.status()).toBe(200);
    expect((await body<Cart | null>(emptyCart)).data).toBeNull();

    const cleared = await api.delete('/api/Cart');
    expect(cleared.status()).toBe(200);

    const staleUpdate = await api.put(`/api/Cart/items/${itemId}`, { data: { quantity: 1 } });
    expect(staleUpdate.status()).toBe(404);
    expect(await body<unknown>(staleUpdate)).toMatchObject({
      isSuccess: false,
      stateCode: 404,
      message: 'The cart is empty.'
    });
    await api.dispose();
  });

  test('checkout returns a controlled error when ZainCash is not configured', async () => {
    const api = await login();
    await clearCart(api);

    try {
      const products = await api.get('/api/Products');
      expect(products.status()).toBe(200);
      const product = (await body<Paged<Product>>(products)).data.items.find((item) => item.titleEn === fixtureProductTitle);
      expect(product).toBeDefined();

      const added = await api.post('/api/Cart/items', { data: { productId: product!.id, quantity: 1 } });
      expect(added.status()).toBe(200);

      const checkout = await api.post('/api/Checkout', { data: { provider: 0 } });
      expect(checkout.status()).toBe(502);
      expect(await body<unknown>(checkout)).toMatchObject({
        isSuccess: false,
        stateCode: 502,
        message: 'ZainCash configuration is missing: ClientId, ClientSecret, SuccessUrl, FailureUrl.',
        data: { provider: 0, reachedProvider: false, providerStatusCode: null, providerErrorCode: null }
      });
    } finally {
      await clearCart(api);
      await api.dispose();
    }
  });

  test('customer can save validated delivery information on the current cart', async () => {
    const api = await login();
    await clearCart(api);

    try {
      const products = await api.get('/api/Products?pageSize=100');
      expect(products.status()).toBe(200);
      const device = (await body<Paged<Product>>(products)).data.items.find(
        (item) => item.titleEn === fixtureDeviceTitle
      );
      expect(device).toBeDefined();

      const added = await api.post('/api/Cart/items', { data: { productId: device!.id, quantity: 1 } });
      expect(added.status()).toBe(200);

      const invalid = await api.post('/api/Checkout/delivery-information', {
        data: {
          recipientName: 'Hussein Ali Osama',
          phoneNumber: '12345',
          preferredDeliveryTime: 'Morning'
        }
      });
      expect(invalid.status()).toBe(400);
      expect((await body<unknown>(invalid)).message).toContain('valid Iraqi mobile number');

      const saved = await api.post('/api/Checkout/delivery-information', {
        data: {
          recipientName: '  Hussein Ali Osama  ',
          phoneNumber: '0770 123 4567',
          additionalPhoneNumber: '0780 123 4567',
          preferredDeliveryTime: 'Evening',
          note: '  Call before arrival.  '
        }
      });
      expect(saved.status()).toBe(200);
      expect(await body<unknown>(saved)).toMatchObject({
        isSuccess: true,
        stateCode: 200,
        message: 'Delivery information saved.',
        data: {
          recipientName: 'Hussein Ali Osama',
          phoneNumber: '0770 123 4567',
          additionalPhoneNumber: '0780 123 4567',
          preferredDeliveryTime: 'Evening',
          note: 'Call before arrival.'
        }
      });

      const cart = await api.get('/api/Cart');
      expect(cart.status()).toBe(200);
      expect((await body<unknown>(cart)).data).toMatchObject({
        recipientName: 'Hussein Ali Osama',
        phoneNumber: '0770 123 4567',
        additionalPhoneNumber: '0780 123 4567',
        preferredDeliveryTime: 'Evening',
        note: 'Call before arrival.'
      });
    } finally {
      await clearCart(api);
      await api.dispose();
    }
  });

  test('clearing an empty cart is idempotent', async () => {
    const api = await login();
    await clearCart(api);

    const response = await api.delete('/api/Cart');
    expect(response.status()).toBe(200);
    expect(await body<null>(response)).toMatchObject({
      isSuccess: true,
      stateCode: 200,
      data: null
    });

    await api.dispose();
  });

  test('checkout requires a delivery address for device purchases', async () => {
    const api = await login();
    await clearCart(api);

    try {
      const products = await api.get('/api/Products?pageSize=100');
      expect(products.status()).toBe(200);
      const device = (await body<Paged<Product>>(products)).data.items.find(
        (item) => item.titleEn === fixtureDeviceTitle
      );
      expect(device).toMatchObject({ productType: 2 });

      const added = await api.post('/api/Cart/items', { data: { productId: device!.id, quantity: 1 } });
      expect(added.status()).toBe(200);

      const checkout = await api.post('/api/Checkout', { data: { provider: 0 } });
      expect(checkout.status()).toBe(400);
      expect(await body<unknown>(checkout)).toMatchObject({
        isSuccess: false,
        stateCode: 400,
        message: 'A delivery address is required for device purchases.'
      });

      const addresses = await api.get('/api/ClientAddresses/my-addresses');
      expect(addresses.status()).toBe(200);
      let addressId = (await body<{ id: string }[]>(addresses)).data[0]?.id;
      if (!addressId) {
        const provinces = await api.get('/api/Provinces?pageSize=100');
        expect(provinces.status()).toBe(200);
        const provincePage = await body<Paged<{ regions: { id: string }[] }>>(provinces);
        const regionId = provincePage.data.items.flatMap((province) => province.regions)[0]?.id;
        expect(regionId).toBeDefined();

        const createdAddress = await api.post('/api/ClientAddresses/my-addresses', {
          data: {
            seconderyPhone: '07800000000',
            adressText: 'E2E delivery address',
            addressPoint: 'Near the test landmark',
            receiveTime: '10:30:00',
            lat: 33.3152,
            lng: 44.3661,
            regionId
          }
        });
        expect(createdAddress.status()).toBe(201);
        addressId = (await body<{ id: string }>(createdAddress)).data.id;
      }
      expect(addressId).toBeDefined();

      const checkoutWithoutDeliveryInformation = await api.post('/api/Checkout', {
        data: { provider: 0, deliveryAddressId: addressId }
      });
      expect(checkoutWithoutDeliveryInformation.status()).toBe(400);
      expect(await body<unknown>(checkoutWithoutDeliveryInformation)).toMatchObject({
        isSuccess: false,
        stateCode: 400,
        message: 'Delivery information is required for device purchases.'
      });
    } finally {
      await clearCart(api);
      await api.dispose();
    }
  });

  test('product source and product type filters accept one or many enum values', async () => {
    const api = await request.newContext({ baseURL });

    const oneSource = await api.get('/api/Products?source=1&pageSize=100');
    expect(oneSource.status()).toBe(200);
    const oneSourcePage = (await body<Paged<Product>>(oneSource)).data;
    expect(oneSourcePage.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ titleEn: fixtureProductTitle, source: 1 })])
    );
    expect(oneSourcePage.items.every((product) => product.source === 1)).toBe(true);

    const manySources = await api.get('/api/Products?source=1&source=2&pageSize=100');
    expect(manySources.status()).toBe(200);
    const manySourcesPage = (await body<Paged<Product>>(manySources)).data;
    expect(manySourcesPage.items.every((product) => [1, 2].includes(product.source))).toBe(true);
    expect(manySourcesPage.totalCount).toBeGreaterThanOrEqual(oneSourcePage.totalCount);

    const oneType = await api.get('/api/Products?productType=0&pageSize=100');
    expect(oneType.status()).toBe(200);
    const oneTypePage = (await body<Paged<Product>>(oneType)).data;
    expect(oneTypePage.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ titleEn: fixtureProductTitle, productType: 0 })])
    );
    expect(oneTypePage.items.every((product) => product.productType === 0)).toBe(true);

    const manyTypes = await api.get('/api/Products?productType=0&productType=4&pageSize=100');
    expect(manyTypes.status()).toBe(200);
    const manyTypesPage = (await body<Paged<Product>>(manyTypes)).data;
    expect(manyTypesPage.items.every((product) => [0, 4].includes(product.productType))).toBe(true);
    expect(manyTypesPage.totalCount).toBeGreaterThanOrEqual(oneTypePage.totalCount);

    await api.dispose();
  });

  test('product details can be filtered by out-of-stock status', async () => {
    const api = await request.newContext({ baseURL });
    const productsResponse = await api.get(
      `/api/Products?titleEn=${encodeURIComponent(fixtureProductTitle)}`
    );
    expect(productsResponse.status()).toBe(200);

    const products = (await body<Paged<Product>>(productsResponse)).data.items;
    const product = products.find((item) => item.titleEn === fixtureProductTitle);
    expect(product).toBeDefined();

    const matchingResponse = await api.get(`/api/Products/${product!.id}?outOfStock=false`);
    expect(matchingResponse.status()).toBe(200);
    expect((await body<Product>(matchingResponse)).data.id).toBe(product!.id);

    const mismatchingResponse = await api.get(`/api/Products/${product!.id}?outOfStock=true`);
    expect(mismatchingResponse.status()).toBe(404);
    expect(await body<unknown>(mismatchingResponse)).toMatchObject({
      isSuccess: false,
      stateCode: 404,
      message: 'Resource not found.'
    });

    await api.dispose();
  });

  test('platform Nojoom routes enforce subscription and device filters', async () => {
    const api = await request.newContext({ baseURL });

    // Conflicting query values must not override the route's fixed classification.
    const subscriptionsResponse = await api.get(
      '/api/Platforms/nojoom/subscriptions?source=2&productType=2&pageSize=100'
    );
    expect(subscriptionsResponse.status()).toBe(200);
    const subscriptions = (await body<Paged<Product>>(subscriptionsResponse)).data;
    expect(subscriptions.items).toEqual(expect.arrayContaining([
      expect.objectContaining({
        titleEn: fixtureNojoomSubscriptionTitle,
        source: 1,
        productType: 4
      })
    ]));
    expect(subscriptions.items.every((product) => product.source === 1 && product.productType === 4)).toBe(true);

    const devicesResponse = await api.get(
      '/api/Platforms/nojoom/devices?source=2&productType=4&pageSize=100'
    );
    expect(devicesResponse.status()).toBe(200);
    const devices = (await body<Paged<Product>>(devicesResponse)).data;
    expect(devices.items).toEqual(expect.arrayContaining([
      expect.objectContaining({ titleEn: fixtureDeviceTitle, source: 1, productType: 2 })
    ]));
    expect(devices.items.every(
      (product) => product.source === 1 && [2, 3].includes(product.productType)
    )).toBe(true);

    await api.dispose();
  });

  test('global app search returns only app-facing entity types', async () => {
    const api = await request.newContext({ baseURL });
    const response = await api.get('/api/search', {
      params: { query: 'E2E', pageNumber: 1, pageSize: 20 }
    });
    expect(response.status()).toBe(200);

    const envelope = await body<Paged<SearchResult>>(response);
    expect(envelope.isSuccess).toBe(true);
    expect(envelope.data.items).toEqual(expect.arrayContaining([
      expect.objectContaining({ entityType: 'Brand', subtitle: 'E2E Brand' }),
      expect.objectContaining({ entityType: 'Platform', subtitle: 'E2E Platform' }),
      expect.objectContaining({ entityType: 'Product', subtitle: fixtureProductTitle })
    ]));
    expect(envelope.data.items.every((item) =>
      ['Brand', 'Offer', 'Platform', 'Product'].includes(item.entityType)
    )).toBe(true);

    const privateEntitySearch = await api.get('/api/search', { params: { query: 'e2e.customer' } });
    expect(privateEntitySearch.status()).toBe(200);
    expect((await body<Paged<SearchResult>>(privateEntitySearch)).data.totalCount).toBe(0);

    const appOpenApi = await api.get('/openapi/app.json');
    expect((await appOpenApi.json()).paths).toHaveProperty('/api/search');
    const dashboardOpenApi = await api.get('/openapi/dashboard.json');
    expect((await dashboardOpenApi.json()).paths).not.toHaveProperty('/api/search');
    await api.dispose();
  });

  test('customer can preview and apply a product-scoped promo code restricted by phone number', async () => {
    const api = await login();
    const admin = await adminLogin();
    await clearCart(api);
    let promotionId: string | undefined;

    try {
      const products = await api.get('/api/Products');
      const product = (await body<Paged<Product>>(products)).data.items.find((item) => item.titleEn === fixtureProductTitle);
      expect(product).toBeDefined();

      const added = await api.post('/api/Cart/items', { data: { productId: product!.id, quantity: 1 } });
      expect(added.status()).toBe(200);

      const promoCode = `PREVIEW-${Date.now()}`;
      const created = await admin.post('/api/Promotions', {
        data: {
          promoCode,
          discountType: 1,
          discountAmount: 10,
          startAt: new Date(Date.now() - 60_000).toISOString(),
          endAt: new Date(Date.now() + 86_400_000).toISOString(),
          active: true,
          totalUsagePerUser: 1,
          totalUsage: 5,
          context: {
            context: 0,
            contextIds: [product!.id],
            phoneNumbers: ['+964 700 000 0000']
          }
        }
      });
      expect(created.status()).toBe(201);
      promotionId = (await body<{ id: string }>(created)).data.id;

      const preview = await api.post('/api/Checkout/promotion/preview', { data: { promoCode: promoCode.toLowerCase() } });
      expect(preview.status()).toBe(200);
      expect((await body<PromotionPreview>(preview)).data).toMatchObject({
        promotionId,
        promoCode,
        subtotal: 1000,
        existingDiscountAmount: 100,
        promotionDiscountAmount: 90,
        taxAmount: 50,
        totalAmount: 860
      });

      const checkout = await api.post('/api/Checkout', {
        data: { provider: 0, promoCode: promoCode.toLowerCase() }
      });
      expect(checkout.status()).toBe(502);

      const cart = await api.get('/api/Cart');
      expect(cart.status()).toBe(200);
      expect((await body<Cart>(cart)).data).toMatchObject({
        promotionId,
        promotionDiscountAmount: 90,
        totalAmount: 860
      });
    } finally {
      if (promotionId) await admin.delete(`/api/Promotions/${promotionId}`);
      await clearCart(api);
      await admin.dispose();
      await api.dispose();
    }
  });

  test('checkout refuses an empty cart before any payment gateway call', async () => {
    const api = await login();
    await clearCart(api);

    const response = await api.post('/api/Checkout', { data: { provider: 1 } });
    expect(response.status()).toBe(400);
    const envelope = await body<unknown>(response);
    expect(envelope).toMatchObject({ isSuccess: false, stateCode: 400, message: 'The cart is empty.' });
    await api.dispose();
  });
});
