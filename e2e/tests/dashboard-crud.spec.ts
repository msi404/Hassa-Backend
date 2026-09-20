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

type Resource = {
  id: string;
};

type Product = Resource & {
  titleEn: string;
};

type Offer = Resource & {
  title: string;
  originalPrice: number;
  discountAmount: number;
  finalPrice: number;
  items: Array<{ productId: string; displayOrder: number }>;
};

const baseURL = 'http://127.0.0.1:5192';
const runId = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;

async function body<T>(response: APIResponse) {
  return (await response.json()) as ApiEnvelope<T>;
}

async function expectNotFound(api: APIRequestContext, route: string) {
  const response = await api.get(route);
  expect(response.status()).toBe(404);
  expect(await body<unknown>(response)).toMatchObject({ isSuccess: false, stateCode: 404 });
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
  return verifyEnvelope.data.token;
}

async function loginAsAdmin(): Promise<APIRequestContext> {
  const anonymous = await request.newContext({ baseURL });
  const token = await loginViaOtp(anonymous, 'e2e.admin', 'E2eAdmin!12345');
  await anonymous.dispose();
  return request.newContext({
    baseURL,
    extraHTTPHeaders: { Authorization: `Bearer ${token}` }
  });
}

async function loginAsCustomer(): Promise<APIRequestContext> {
  const anonymous = await request.newContext({ baseURL });
  const token = await loginViaOtp(anonymous, 'e2e.customer', 'E2eCustomer!123');
  await anonymous.dispose();
  return request.newContext({
    baseURL,
    extraHTTPHeaders: { Authorization: `Bearer ${token}` }
  });
}

test.describe('Dashboard CRUD API coverage', () => {
  test('anonymous callers cannot reach dashboard data or mutations', async () => {
    const api = await request.newContext({ baseURL });
    expect((await api.get('/api/Payments')).status()).toBe(401);
    expect((await api.get('/api/Orders')).status()).toBe(401);
    expect((await api.post('/api/Products', { data: {} })).status()).toBe(401);
    expect((await api.post('/api/Cards/hold', { form: { companyCardTypeId: '1' } })).status()).toBe(401);
    await api.dispose();
  });

  test('authenticated users without dynamic permissions receive 403', async () => {
    const api = await loginAsCustomer();
    expect((await api.get('/api/Payments')).status()).toBe(403);
    expect((await api.get('/api/Orders')).status()).toBe(403);
    expect((await api.post('/api/Products', { data: {} })).status()).toBe(403);
    await api.dispose();
  });

  test('brands require an admin for dashboard create, update, and soft delete', async () => {
    const api = await loginAsAdmin();
    const title = `E2E Brand ${runId}`;
    const titleEn = `E2E Brand EN ${runId}`;

    const created = await api.post('/api/Brands', { data: { title, titleEn, imagePath: '/images/e2e-brand.png' } });
    expect(created.status()).toBe(201);
    const createdBrand = await body<Resource & { title: string; titleEn: string }>(created);
    expect(createdBrand).toMatchObject({ isSuccess: true, stateCode: 201, data: { title, titleEn } });

    const id = createdBrand.data.id;
    const listed = await api.get(`/api/Brands?search=${encodeURIComponent(runId)}`);
    expect(listed.status()).toBe(200);
    expect((await body<Paged<Resource>>(listed)).data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ id })])
    );

    const loaded = await api.get(`/api/Brands/${id}`);
    expect(loaded.status()).toBe(200);
    expect((await body<{ titleEn: string }>(loaded)).data.titleEn).toBe(titleEn);

    const updatedTitleEn = `${titleEn} Updated`;
    const updated = await api.put(`/api/Brands/${id}`, {
      data: { title: `${title} Updated`, titleEn: updatedTitleEn, imagePath: '/images/e2e-brand-updated.png' }
    });
    expect(updated.status()).toBe(200);
    expect((await body<{ titleEn: string }>(updated)).data.titleEn).toBe(updatedTitleEn);

    const deleted = await api.delete(`/api/Brands/${id}`);
    expect(deleted.status()).toBe(200);
    expect((await body<boolean>(deleted)).data).toBe(true);
    await expectNotFound(api, `/api/Brands/${id}`);
    await api.dispose();
  });

  test('banners support CRUD and location filtering', async () => {
    const api = await loginAsAdmin();
    const title = `E2E Banner ${runId}`;
    const titleEn = `E2E Banner EN ${runId}`;

    const created = await api.post('/api/Banners', {
      data: {
        title,
        titleEn,
        description: 'وصف بانر الاختبار',
        descriptionEn: 'E2E banner description',
        imagePath: '/images/banners/e2e-crud.png',
        location: 0
      }
    });
    expect(created.status()).toBe(201);
    const createdBanner = await body<Resource & { titleEn: string; location: number }>(created);
    expect(createdBanner.data).toMatchObject({ titleEn, location: 0 });
    const id = createdBanner.data.id;

    const cardBanners = await api.get(`/api/Banners?location=0&search=${encodeURIComponent(runId)}`);
    expect(cardBanners.status()).toBe(200);
    expect((await body<Paged<Resource & { location: number }>>(cardBanners)).data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ id, location: 0 })])
    );

    const invalidLocation = await api.post('/api/Banners', {
      data: {
        title,
        titleEn,
        description: 'وصف غير صالح',
        descriptionEn: 'Invalid location',
        imagePath: '/images/banners/invalid.png',
        location: 2
      }
    });
    expect(invalidLocation.status()).toBe(400);

    const updated = await api.put(`/api/Banners/${id}`, {
      data: {
        title: `${title} Updated`,
        titleEn: `${titleEn} Updated`,
        description: 'وصف بانر الأجهزة',
        descriptionEn: 'Devices banner description',
        imagePath: '/images/banners/e2e-crud-updated.png',
        location: 1
      }
    });
    expect(updated.status()).toBe(200);
    expect((await body<{ location: number }>(updated)).data.location).toBe(1);

    const deleted = await api.delete(`/api/Banners/${id}`);
    expect(deleted.status()).toBe(200);
    await expectNotFound(api, `/api/Banners/${id}`);
    await api.dispose();
  });

  test('platforms support authenticated dashboard CRUD and public parent listing', async () => {
    const api = await loginAsAdmin();
    const name = `E2E Platform ${runId}`;
    const nameEn = `E2E Platform EN ${runId}`;

    const created = await api.post('/api/Platforms', {
      data: { name, nameEn, imagePath: '/images/e2e-platform.png', color1: '#112233', color2: '#445566', platformApiId: `e2e-${runId}` }
    });
    expect(created.status()).toBe(201);
    const createdPlatform = await body<Resource & { name: string; nameEn: string }>(created);
    expect(createdPlatform.data).toMatchObject({ name, nameEn });
    const id = createdPlatform.data.id;

    const parents = await api.get(`/api/Platforms/Parants?search=${encodeURIComponent(runId)}`);
    expect(parents.status()).toBe(200);
    const parentData = await body<Paged<{ id: string }>>(parents);
    expect(parentData.data.items).toEqual(expect.arrayContaining([expect.objectContaining({ id })]));

    const updatedNameEn = `${nameEn} Updated`;
    const updated = await api.put(`/api/Platforms/${id}`, {
      data: { name: `${name} Updated`, nameEn: updatedNameEn, imagePath: '/images/e2e-platform-updated.png', color1: '#000000', color2: '#FFFFFF', platformApiId: `e2e-updated-${runId}` }
    });
    expect(updated.status()).toBe(200);
    expect((await body<{ nameEn: string }>(updated)).data.nameEn).toBe(updatedNameEn);

    const deleted = await api.delete(`/api/Platforms/${id}`);
    expect(deleted.status()).toBe(200);
    await expectNotFound(api, `/api/Platforms/${id}`);
    await api.dispose();
  });

  test('platform types support CRUD and classify root platforms', async () => {
    const api = await loginAsAdmin();
    const name = `E2E Platform Type ${runId}`;
    const nameEn = `E2E Platform Type EN ${runId}`;

    const createdTypeResponse = await api.post('/api/PlatformTypes', {
      data: { name, nameEn, imagePath: '/images/platform-types/e2e-crud.png' }
    });
    expect(createdTypeResponse.status()).toBe(201);
    const createdType = await body<Resource & { name: string; nameEn: string }>(createdTypeResponse);
    expect(createdType.data).toMatchObject({ name, nameEn });
    const platformTypeId = createdType.data.id;

    const platformResponse = await api.post('/api/Platforms', {
      data: {
        name: `Typed Platform ${runId}`,
        nameEn: `Typed Platform EN ${runId}`,
        imagePath: '/images/platforms/e2e-typed.png',
        platformApiId: `typed-${runId}`,
        platformTypeId
      }
    });
    expect(platformResponse.status()).toBe(201);
    const platform = await body<Resource & { platformTypeId: string }>(platformResponse);
    expect(platform.data.platformTypeId).toBe(platformTypeId);
    const platformId = platform.data.id;

    const loadedType = await api.get(`/api/PlatformTypes/${platformTypeId}`);
    expect(loadedType.status()).toBe(200);
    expect((await body<{ platforms: Array<{ id: string }> }>(loadedType)).data.platforms).toEqual(
      expect.arrayContaining([expect.objectContaining({ id: platformId })])
    );

    const filteredPlatforms = await api.get(`/api/Platforms?platformTypeId=${platformTypeId}`);
    expect(filteredPlatforms.status()).toBe(200);
    expect((await body<Paged<{ id: string; platformTypeId: string }>>(filteredPlatforms)).data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ id: platformId, platformTypeId })])
    );

    const invalidChild = await api.post('/api/Platforms', {
      data: {
        name: `Invalid Typed Child ${runId}`,
        nameEn: `Invalid Typed Child EN ${runId}`,
        imagePath: '/images/platforms/invalid-child.png',
        platformParantId: platformId,
        platformTypeId
      }
    });
    expect(invalidChild.status()).toBe(400);

    const deleteInUse = await api.delete(`/api/PlatformTypes/${platformTypeId}`);
    expect(deleteInUse.status()).toBe(400);

    const updatedNameEn = `${nameEn} Updated`;
    const updatedType = await api.put(`/api/PlatformTypes/${platformTypeId}`, {
      data: { name: `${name} Updated`, nameEn: updatedNameEn, imagePath: '/images/platform-types/e2e-updated.png' }
    });
    expect(updatedType.status()).toBe(200);
    expect((await body<{ nameEn: string }>(updatedType)).data.nameEn).toBe(updatedNameEn);

    const deletedPlatform = await api.delete(`/api/Platforms/${platformId}`);
    expect(deletedPlatform.status()).toBe(200);

    const deletedType = await api.delete(`/api/PlatformTypes/${platformTypeId}`);
    expect(deletedType.status()).toBe(200);
    await expectNotFound(api, `/api/PlatformTypes/${platformTypeId}`);
    await api.dispose();
  });

  test('promotions require an admin and support CRUD with filtering', async () => {
    const api = await loginAsAdmin();
    const promoCode = `E2E-${runId}`.toUpperCase();
    const products = await api.get('/api/Products?search=E2E%20Test%20Product');
    const product = (await body<Paged<Product>>(products)).data.items.find((item) => item.titleEn === 'E2E Test Product');
    expect(product).toBeDefined();
    const startAt = new Date(Date.now() - 60_000).toISOString();
    const endAt = new Date(Date.now() + 86_400_000).toISOString();

    const created = await api.post('/api/Promotions', {
      data: {
        promoCode,
        discountType: 0,
        discountAmount: 50,
        startAt,
        endAt,
        active: true,
        totalUsagePerUser: 2,
        totalUsage: 10,
        context: { context: 0, contextIds: [product!.id], phoneNumbers: ['+964 700 000 0000'] }
      }
    });
    expect(created.status()).toBe(201);
    const createdPromotion = await body<Resource & {
      promoCode: string;
      discountAmount: number;
      active: boolean;
      totalUsagePerUser: number;
      totalUsage: number;
      context: { id: string; promotionId: string; context: number; contextIds: string[]; phoneNumbers: string[] };
    }>(created);
    expect(createdPromotion.data).toMatchObject({
      promoCode,
      discountAmount: 50,
      active: true,
      totalUsagePerUser: 2,
      totalUsage: 10,
      context: { promotionId: expect.any(String), context: 0, contextIds: [product!.id], phoneNumbers: ['7000000000'] }
    });
    const id = createdPromotion.data.id;
    const contextId = createdPromotion.data.context.id;

    const contexts = await api.get(`/api/Contexts?promotionId=${id}&contextId=${product!.id}`);
    expect(contexts.status()).toBe(200);
    expect((await body<Paged<{ id: string; promotionId: string }>>(contexts)).data.items).toEqual([
      expect.objectContaining({ id: contextId, promotionId: id })
    ]);

    const contextByPromotion = await api.get(`/api/Contexts/by-promotion/${id}`);
    expect(contextByPromotion.status()).toBe(200);
    expect((await body<{ id: string; promotionId: string }>(contextByPromotion)).data)
      .toMatchObject({ id: contextId, promotionId: id });

    const listed = await api.get(`/api/Promotions?promoCode=${encodeURIComponent(promoCode)}`);
    expect(listed.status()).toBe(200);
    expect((await body<Paged<{ id: string; promoCode: string }>>(listed)).data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ id, promoCode })])
    );

    const updatedCode = `${promoCode}-UPDATED`;
    const updated = await api.put(`/api/Promotions/${id}`, {
      data: {
        promoCode: updatedCode,
        discountType: 1,
        discountAmount: 15,
        startAt,
        endAt,
        active: true,
        totalUsagePerUser: 1,
        totalUsage: 5,
        context: { context: 0, contextIds: [product!.id], phoneNumbers: [] }
      }
    });
    expect(updated.status()).toBe(200);
    expect((await body<{ promoCode: string; discountType: number; discountAmount: number }>(updated)).data)
      .toMatchObject({ promoCode: updatedCode, discountType: 1, discountAmount: 15 });

    const deleted = await api.delete(`/api/Promotions/${id}`);
    expect(deleted.status()).toBe(200);
    await expectNotFound(api, `/api/Promotions/${id}`);
    await api.dispose();
  });

  test('offers require an admin and support CRUD with the seeded product', async () => {
    const api = await loginAsAdmin();
    const products = await api.get('/api/Products?search=E2E%20Test%20Product');
    expect(products.status()).toBe(200);
    const product = (await body<Paged<Product>>(products)).data.items.find((item) => item.titleEn === 'E2E Test Product');
    expect(product).toBeDefined();

    const startDate = new Date(Date.now() - 60_000).toISOString();
    const endDate = new Date(Date.now() + 86_400_000).toISOString();
    const title = `E2E Offer ${runId}`;
    const created = await api.post('/api/Offers', {
      data: {
        title,
        description: 'Offer created by Playwright.',
        imagePath: '/images/e2e-offer.png',
        discountPrice: 100,
        isActive: true,
        startDate,
        endDate,
        items: [{ productId: product!.id, displayOrder: 1 }]
      }
    });
    expect(created.status()).toBe(201);
    const createdOffer = await body<Offer>(created);
    expect(createdOffer.data).toMatchObject({
      title,
      originalPrice: 1000,
      discountAmount: 100,
      finalPrice: 900,
      items: [expect.objectContaining({ productId: product!.id, displayOrder: 1 })]
    });
    const id = createdOffer.data.id;

    const listed = await api.get(`/api/Offers?search=${encodeURIComponent(runId)}`);
    expect(listed.status()).toBe(200);
    expect((await body<Paged<{ id: string; title: string }>>(listed)).data.items).toEqual(
      expect.arrayContaining([expect.objectContaining({ id, title })])
    );

    const updatedTitle = `${title} Updated`;
    const updated = await api.put(`/api/Offers/${id}`, {
      data: {
        title: updatedTitle,
        description: 'Offer updated by Playwright.',
        imagePath: '/images/e2e-offer-updated.png',
        discountPrice: 250,
        isActive: true,
        startDate,
        endDate,
        items: [{ productId: product!.id, displayOrder: 2 }]
      }
    });
    expect(updated.status()).toBe(200);
    expect((await body<Offer>(updated)).data).toMatchObject({
      title: updatedTitle,
      discountAmount: 250,
      finalPrice: 750,
      items: [expect.objectContaining({ productId: product!.id, displayOrder: 2 })]
    });

    const deleted = await api.delete(`/api/Offers/${id}`);
    expect(deleted.status()).toBe(200);
    await expectNotFound(api, `/api/Offers/${id}`);
    await api.dispose();
  });
});
