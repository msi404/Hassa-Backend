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

test.describe('Dashboard CRUD API coverage', () => {
  test('brands support anonymous dashboard create, read, update, and soft delete', async () => {
    const api = await request.newContext({ baseURL });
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

  test('platforms support anonymous dashboard CRUD and parent listing', async () => {
    const api = await request.newContext({ baseURL });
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

  test('promotions support anonymous dashboard CRUD with filtering', async () => {
    const api = await request.newContext({ baseURL });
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

  test('offers support anonymous dashboard CRUD with the seeded product', async () => {
    const api = await request.newContext({ baseURL });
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
