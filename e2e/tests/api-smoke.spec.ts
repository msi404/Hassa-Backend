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
};

type CartItem = {
  id: string;
  quantity: number;
};

type Cart = {
  orderItems: CartItem[];
  subtotal: number;
  discountAmount: number;
  taxAmount: number;
  totalAmount: number;
};

const baseURL = 'http://127.0.0.1:5192';
const fixtureProductTitle = 'E2E Test Product';

async function body<T>(response: APIResponse) {
  return (await response.json()) as ApiEnvelope<T>;
}

async function login(): Promise<APIRequestContext> {
  const anonymous = await request.newContext({ baseURL });
  const response = await anonymous.post('/api/Auth/login', {
    data: { username: 'e2e.customer', password: 'E2eCustomer!123' }
  });
  expect(response.status()).toBe(200);

  const envelope = await body<{ token: string }>(response);
  expect(envelope.isSuccess).toBe(true);
  expect(envelope.data.token).not.toBe('');
  await anonymous.dispose();

  return request.newContext({
    baseURL,
    extraHTTPHeaders: { Authorization: `Bearer ${envelope.data.token}` }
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
    expect(await openApi.json()).toMatchObject({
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

  test('cart routes require a valid bearer token', async () => {
    const api = await request.newContext({ baseURL });
    const response = await api.get('/api/Cart');
    expect(response.status()).toBe(401);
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

    const products = await api.get('/api/Products');
    const productEnvelope = await body<Paged<Product>>(products);
    const product = productEnvelope.data.items.find((item) => item.titleEn === fixtureProductTitle);
    expect(product).toBeDefined();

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
    const removedCart = await body<Cart>(removed);
    expect(removedCart.data.orderItems).toHaveLength(0);

    const cleared = await api.delete('/api/Cart');
    expect(cleared.status()).toBe(200);
    await api.dispose();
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
