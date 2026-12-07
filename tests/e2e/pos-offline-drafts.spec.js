const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const fs = require('node:fs/promises');
const path = require('node:path');

test('cola POS cifrada mantiene borradores entre pestañas y aislados por usuario', async ({ browser, baseURL }) => {
  const context = await browser.newContext({ serviceWorkers: 'block' });
  const firstTab = await context.newPage();
  const secondTab = await context.newPage();
  const tenantId = randomUUID();
  const userId = randomUUID();
  const otherUserId = randomUUID();
  const firstDraftId = randomUUID();
  const secondDraftId = randomUUID();
  const moduleSource = await fs.readFile(path.resolve(__dirname, '../../src/OJunnySyS.Web/wwwroot/js/pos-offline-drafts.js'), 'utf8');

  try {
    for (const page of [firstTab, secondTab])
      await page.route('**/js/pos-offline-drafts.js', route => route.fulfill({ status: 200, contentType: 'text/javascript', body: moduleSource }));
    await Promise.all([firstTab.goto(baseURL), secondTab.goto(baseURL)]);
    const initializeTab = async page => page.evaluate(async ({ userId, tenantId }) => {
      const drafts = await import('/js/pos-offline-drafts.js');
      await drafts.initialize(userId, tenantId);
      window.posOfflineDrafts = drafts;
      window.posTestTenantId = tenantId;
      window.posTestUserId = userId;
    }, { userId, tenantId });
    await Promise.all([initializeTab(firstTab), initializeTab(secondTab)]);

    const draft = (draftId, name, savedAtUtc = new Date().toISOString()) => ({ draftId, registerCode: 'MAIN', savedAtUtc,
      lines: [{ product: { name }, quantity: 1 }] });
    const sensitiveDraftFields = {
      customerId: randomUUID(), sellerId: randomUUID(), isCredit: true, dueDate: '2026-12-31',
      tenders: [{ paymentMethodId: randomUUID(), amount: 125.5 }],
    };
    const inFlightCheckout = {
      customerId: randomUUID(), paymentMethod: 0, payments: [{ paymentMethodId: randomUUID(), amount: 125.5 }],
      idempotencyKey: randomUUID(),
    };
    await Promise.all([
      firstTab.evaluate(value => window.posOfflineDrafts.saveDraft(value), { ...draft(firstDraftId, 'Producto privado pestaña uno'), ...sensitiveDraftFields }),
      secondTab.evaluate(value => window.posOfflineDrafts.saveDraft(value), { ...draft(secondDraftId, 'Producto privado pestaña dos', '2026-01-01T00:00:00.000Z'), ...sensitiveDraftFields, pendingCheckout: inFlightCheckout }),
    ]);

    const draftsFromFirstTab = await firstTab.evaluate(() => window.posOfflineDrafts.loadDrafts());
    expect(draftsFromFirstTab.map(value => value.draftId).sort()).toEqual([firstDraftId, secondDraftId].sort());
    for (const restored of draftsFromFirstTab) {
      expect(restored).not.toHaveProperty('customerId');
      expect(restored).not.toHaveProperty('sellerId');
      expect(restored).not.toHaveProperty('isCredit');
      expect(restored).not.toHaveProperty('dueDate');
      expect(restored).not.toHaveProperty('tenders');
    }
    expect(draftsFromFirstTab.find(value => value.draftId === secondDraftId).pendingCheckout).toEqual(inFlightCheckout);
    expect(await firstTab.evaluate(() => window.posOfflineDrafts.loadDraft())).toMatchObject({ draftId: secondDraftId });
    const encryptedRecord = await firstTab.evaluate(async draftId => {
      const scopeHash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${window.posTestTenantId}:${window.posTestUserId}`));
      const scope = Array.from(new Uint8Array(scopeHash), byte => byte.toString(16).padStart(2, '0')).join('');
      const request = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
      const recordRequest = db.transaction('draftItems', 'readonly').objectStore('draftItems').get(`${scope}:${draftId}`);
      const record = await new Promise((resolve, reject) => { recordRequest.onsuccess = () => resolve(recordRequest.result); recordRequest.onerror = () => reject(recordRequest.error); });
      db.close();
      return Boolean(record && record.iv?.length === 12 && record.cipherText instanceof ArrayBuffer);
    }, secondDraftId);
    expect(encryptedRecord).toBe(true);

    await firstTab.evaluate(draftId => window.posOfflineDrafts.deleteDraft(draftId), firstDraftId);
    expect((await firstTab.evaluate(() => window.posOfflineDrafts.loadDrafts())).map(value => value.draftId)).toEqual([secondDraftId]);

    const isolatedCount = await secondTab.evaluate(async ({ otherUserId, tenantId }) => {
      await window.posOfflineDrafts.initialize(otherUserId, tenantId);
      return (await window.posOfflineDrafts.loadDrafts()).length;
    }, { otherUserId, tenantId });
    expect(isolatedCount).toBe(0);
    expect((await firstTab.evaluate(() => window.posOfflineDrafts.loadDrafts())).map(value => value.draftId)).toEqual([secondDraftId]);
    // A damaged encrypted record must remain available for recovery. In particular,
    // never silently erase an order whose checkout response might have been lost.
    const recovery = await firstTab.evaluate(async draftId => {
      const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${window.posTestTenantId}:${window.posTestUserId}`));
      const scope = Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join('');
      const request = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
      const key = `${scope}:${draftId}`;
      const damaged = { iv: Array(12).fill(0), cipherText: new Uint8Array([1, 2, 3]).buffer };
      const transaction = db.transaction('draftItems', 'readwrite');
      transaction.objectStore('draftItems').put(damaged, key);
      await new Promise((resolve, reject) => { transaction.oncomplete = resolve; transaction.onerror = () => reject(transaction.error); });
      let message;
      try { await window.posOfflineDrafts.loadDrafts(); } catch (error) { message = error.message; }
      const retained = await new Promise((resolve, reject) => {
        const read = db.transaction('draftItems', 'readonly').objectStore('draftItems').get(key);
        read.onsuccess = () => resolve(Boolean(read.result)); read.onerror = () => reject(read.error);
      });
      db.close();
      return { message, retained };
    }, secondDraftId);
    expect(recovery.message).toContain('Sus datos se conservaron');
    expect(recovery.retained).toBe(true);
  } finally {
    await firstTab.evaluate(() => window.posOfflineDrafts?.clearDraft()).catch(() => {});
    await firstTab.evaluate(async ({ tenantId, userIds }) => {
      const request = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
      const scopes = await Promise.all(userIds.map(async userId => {
        const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${tenantId}:${userId}`));
        return Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join('');
      }));
      const transaction = db.transaction(['keys', 'draftItems', 'catalogs'], 'readwrite');
      const keys = transaction.objectStore('keys');
      const draftItems = transaction.objectStore('draftItems');
      const catalog = transaction.objectStore('catalogs');
      for (const scope of scopes) { keys.delete(scope); keys.delete(`${scope}:signing`); catalog.delete(scope); }
      const allKeys = draftItems.getAllKeys();
      allKeys.onsuccess = () => {
        for (const key of allKeys.result)
          if (typeof key === 'string' && scopes.some(scope => key.startsWith(`${scope}:`))) draftItems.delete(key);
      };
      await new Promise((resolve, reject) => { transaction.oncomplete = resolve; transaction.onerror = () => reject(transaction.error); transaction.onabort = () => reject(transaction.error); });
      db.close();
    }, { tenantId, userIds: [userId, otherUserId] }).catch(() => {});
    await context.close();
  }
});

test('migrar la cola agregada simultáneamente desde dos pestañas no duplica los borradores', async ({ browser, baseURL }) => {
  const context = await browser.newContext({ serviceWorkers: 'block' });
  const firstTab = await context.newPage();
  const secondTab = await context.newPage();
  const tenantId = randomUUID();
  const userId = randomUUID();
  const moduleSource = await fs.readFile(path.resolve(__dirname, '../../src/OJunnySyS.Web/wwwroot/js/pos-offline-drafts.js'), 'utf8');

  try {
    for (const page of [firstTab, secondTab])
      await page.route('**/js/pos-offline-drafts.js', route => route.fulfill({ status: 200, contentType: 'text/javascript', body: moduleSource }));
    await Promise.all([firstTab.goto(baseURL), secondTab.goto(baseURL)]);
    const initializeTab = async page => page.evaluate(async ({ userId, tenantId }) => {
      const drafts = await import('/js/pos-offline-drafts.js');
      await drafts.initialize(userId, tenantId);
      window.posOfflineDrafts = drafts;
      window.posTestScope = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${tenantId}:${userId}`))
        .then(hash => Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join(''));
    }, { userId, tenantId });
    await Promise.all([initializeTab(firstTab), initializeTab(secondTab)]);

    await firstTab.evaluate(async () => {
      const dbRequest = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { dbRequest.onsuccess = () => resolve(dbRequest.result); dbRequest.onerror = () => reject(dbRequest.error); });
      const key = await new Promise((resolve, reject) => {
        const request = db.transaction('keys', 'readonly').objectStore('keys').get(window.posTestScope);
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
      });
      const legacy = [{ registerCode: 'MAIN', savedAtUtc: '2026-01-02T00:00:00.000Z', lines: [{ product: { name: 'Borrador migrado' }, quantity: 2 }] }];
      const iv = crypto.getRandomValues(new Uint8Array(12));
      const cipherText = await crypto.subtle.encrypt({ name: 'AES-GCM', iv }, key, new TextEncoder().encode(JSON.stringify(legacy)));
      await new Promise((resolve, reject) => {
        const transaction = db.transaction('drafts', 'readwrite');
        transaction.objectStore('drafts').put({ iv: Array.from(iv), cipherText }, window.posTestScope);
        transaction.oncomplete = resolve;
        transaction.onerror = () => reject(transaction.error);
        transaction.onabort = () => reject(transaction.error);
      });
      db.close();
    });

    const results = await Promise.all([firstTab, secondTab].map(page => page.evaluate(() => window.posOfflineDrafts.loadDrafts())));
    expect(results[0]).toHaveLength(1);
    expect(results[1]).toHaveLength(1);
    expect(results[0][0].draftId).toMatch(/^legacy-/);
    expect(results[0][0].draftId).toBe(results[1][0].draftId);
    expect(results[0][0].lines[0].product.name).toBe('Borrador migrado');

    const remainingRecords = await firstTab.evaluate(async () => {
      const dbRequest = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { dbRequest.onsuccess = () => resolve(dbRequest.result); dbRequest.onerror = () => reject(dbRequest.error); });
      const result = await new Promise((resolve, reject) => {
        const transaction = db.transaction(['drafts', 'draftItems'], 'readonly');
        const legacyRequest = transaction.objectStore('drafts').get(window.posTestScope);
        const draftsRequest = transaction.objectStore('draftItems').getAllKeys();
        transaction.oncomplete = () => resolve({ legacy: legacyRequest.result ?? null, drafts: draftsRequest.result.filter(key => key.startsWith(`${window.posTestScope}:`)) });
        transaction.onerror = () => reject(transaction.error);
      });
      db.close();
      return result;
    });
    expect(remainingRecords.legacy).toBeNull();
    expect(remainingRecords.drafts).toHaveLength(1);
  } finally {
    await firstTab.evaluate(async ({ tenantId, userId }) => {
      const scope = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${tenantId}:${userId}`))
        .then(hash => Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join(''));
      const request = indexedDB.open('ojunnysy-pos-private-v1', 2);
      const db = await new Promise((resolve, reject) => { request.onsuccess = () => resolve(request.result); request.onerror = () => reject(request.error); });
      const transaction = db.transaction(['keys', 'drafts', 'draftItems', 'catalogs'], 'readwrite');
      transaction.objectStore('keys').delete(scope);
      transaction.objectStore('keys').delete(`${scope}:signing`);
      transaction.objectStore('drafts').delete(scope);
      transaction.objectStore('catalogs').delete(scope);
      const draftStore = transaction.objectStore('draftItems');
      const allKeys = draftStore.getAllKeys();
      allKeys.onsuccess = () => allKeys.result.filter(key => typeof key === 'string' && key.startsWith(`${scope}:`)).forEach(key => draftStore.delete(key));
      await new Promise((resolve, reject) => { transaction.oncomplete = resolve; transaction.onerror = () => reject(transaction.error); transaction.onabort = () => reject(transaction.error); });
      db.close();
    }, { tenantId, userId }).catch(() => {});
    await context.close();
  }
});
