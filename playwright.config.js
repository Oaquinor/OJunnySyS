const { defineConfig } = require('@playwright/test');
const path = require('node:path');

const baseURL = process.env.OJUNNYSYS_E2E_BASE_URL || 'http://127.0.0.1:5162';
const connectionString = process.env.OJUNNYSYS_E2E_CONNECTION
  || 'Server=127.0.0.1;Port=3307;Database=OJunnySyS_E2ETests;User ID=root;Password=;Allow User Variables=True';

module.exports = defineConfig({
  testDir: './tests/e2e',
  fullyParallel: false,
  // E2E specs share one tenant/database and several flows intentionally mutate its roles, plan and cash sessions.
  // Running files concurrently races those shared records and creates misleading navigation/workflow failures.
  workers: 1,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  retries: process.env.CI ? 1 : 0,
  use: {
    baseURL,
    serviceWorkers: 'block',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  // Attaching to a manually started server must never reset its database during startup.
  webServer: process.env.OJUNNYSYS_E2E_REUSE_SERVER === '1' ? undefined : {
    command: 'node tests/e2e/start-server.js',
    url: `${baseURL}/account/login`,
    reuseExistingServer: false,
    timeout: Number(process.env.OJUNNYSYS_E2E_STARTUP_TIMEOUT_MS || 180_000),
    env: {
      ASPNETCORE_ENVIRONMENT: 'Development',
      ASPNETCORE_URLS: baseURL,
      'ConnectionStrings__OjunnySyS': connectionString,
      'Database__ApplyMigrationsOnStartup': 'true',
      'BootstrapAdmin__Email': 'e2e-admin@ojunny.test',
      'BootstrapAdmin__Password': 'E2e-local-2026!',
      'BootstrapAdmin__DisplayName': 'E2E Administrator',
      'RateLimiting__Authentication__PermitLimit': '100',
      // Several shared-IP browser tests accept real invitations; production retains 5/15min.
      'RateLimiting__Registration__PermitLimit': '100',
      'Email__Smtp__Host': process.env.OJUNNYSYS_E2E_SMTP_HOST || '',
      'Email__Smtp__Port': process.env.OJUNNYSYS_E2E_SMTP_HOST ? (process.env.OJUNNYSYS_E2E_SMTP_PORT || '1025') : '587',
      'Email__Smtp__FromAddress': 'no-reply@ojunny.test',
      'Email__Smtp__FromName': 'OJunnySyS E2E',
      'Email__Smtp__EnableSsl': process.env.OJUNNYSYS_E2E_SMTP_HOST ? 'false' : 'true',
      'PublicBaseUrl': baseURL,
      'OJUNNYSYS_E2E_WEB_DLL': process.env.OJUNNYSYS_E2E_WEB_DLL || path.resolve('src/OJunnySyS.Web/bin/Release/net10.0/OJunnySyS.Web.dll'),
      'Logging__LogLevel__Default': 'Warning',
      'Logging__LogLevel__Microsoft.AspNetCore.Components.Server.Circuits': 'Debug',
      'Logging__LogLevel__Microsoft.AspNetCore.SignalR': 'Information',
      'Logging__LogLevel__Microsoft.AspNetCore.Http.Connections': 'Information',
    },
  },
});
