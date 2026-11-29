const { defineConfig } = require('@playwright/test');

const baseURL = 'http://127.0.0.1:5162';
const connectionString = process.env.OJUNNYSYS_E2E_CONNECTION
  || 'Server=127.0.0.1;Port=3307;Database=OJunnySyS_E2ETests;User ID=root;Password=;Allow User Variables=True';

module.exports = defineConfig({
  testDir: './tests/e2e',
  fullyParallel: false,
  workers: process.env.CI ? 1 : undefined,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  retries: process.env.CI ? 1 : 0,
  use: {
    baseURL,
    serviceWorkers: 'block',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  webServer: {
    command: 'dotnet run --no-build --configuration Release --no-launch-profile --project src/OJunnySyS.Web/OJunnySyS.Web.csproj --urls http://127.0.0.1:5162',
    url: `${baseURL}/account/login`,
    reuseExistingServer: false,
    timeout: 180_000,
    env: {
      ASPNETCORE_ENVIRONMENT: 'Development',
      ASPNETCORE_URLS: baseURL,
      'ConnectionStrings__OjunnySyS': connectionString,
      'Database__ApplyMigrationsOnStartup': 'true',
      'BootstrapAdmin__Email': 'e2e-admin@ojunny.test',
      'BootstrapAdmin__Password': 'E2e-local-2026!',
      'BootstrapAdmin__DisplayName': 'E2E Administrator',
      'PublicBaseUrl': baseURL,
      'Logging__LogLevel__Default': 'Warning',
    },
  },
});
