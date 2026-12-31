const { expect } = require('@playwright/test');

// El HTML inicial puede estar visible antes de que el circuito acepte clics.
async function openLocalWorkspace(page, baseURL, path) {
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(new URL(baseURL).hostname);
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(path));
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña', { exact: true }).fill('E2e-local-2026!');
  await Promise.all([
    waitForInteractiveRender(page),
    page.getByRole('button', { name: 'Iniciar sesión' }).click(),
  ]);
  await expect(page).toHaveURL(path);
}

// Al navegar puede cerrarse el circuito anterior antes de que se conecte el nuevo.
function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const sockets = new Set();
    const timer = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 24000);
    function onFrame(frame) {
      if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
    }
    function onSocket(socket) {
      if (!socket.url().includes('/_blazor')) return;
      sockets.add(socket);
      socket.on('framereceived', onFrame);
    }
    function finish(error) {
      clearTimeout(timer);
      page.off('websocket', onSocket);
      for (const socket of sockets) socket.off('framereceived', onFrame);
      if (error) reject(error); else resolve();
    }
    page.on('websocket', onSocket);
  });
}

module.exports = { openLocalWorkspace, waitForInteractiveRender };
