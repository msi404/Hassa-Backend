import { defineConfig } from '@playwright/test';

const testEnvironment = {
  ASPNETCORE_ENVIRONMENT: 'Testing',
  DOTNET_ENVIRONMENT: 'Testing',
  ConnectionStrings__DefaultConnection:
    'Host=127.0.0.1;Port=55432;Database=hassa_e2e;Username=hassa_e2e;Password=hassa_e2e',
  Jwt__SecretKey: 'e2e-only-jwt-secret-0123456789-abcdefghijklmnopqrstuvwxyz-ABCDEFGHIJKLMNOPQRSTUVWXYZ-0123456789',
  Testing__DisableBackgroundJobs: 'true'
};

export default defineConfig({
  testDir: './e2e/tests',
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  workers: 1,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: 'http://127.0.0.1:5192',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure'
  },
  webServer: {
    command: 'dotnet run --project Hassa_Backend/Hassa_Backend.csproj --configuration Release --no-restore --urls http://127.0.0.1:5192',
    url: 'http://127.0.0.1:5192/openapi/app.json',
    timeout: 60_000,
    reuseExistingServer: false,
    env: testEnvironment
  }
});
