import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { dirname, resolve } from 'node:path';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const composeFile = 'docker-compose.test.yml';
const testEnvironment = {
  ...process.env,
  ASPNETCORE_ENVIRONMENT: 'Testing',
  DOTNET_ENVIRONMENT: 'Testing',
  ConnectionStrings__DefaultConnection:
    'Host=127.0.0.1;Port=55432;Database=hassa_e2e;Username=hassa_e2e;Password=hassa_e2e',
  Jwt__SecretKey: 'e2e-only-jwt-secret-0123456789-abcdefghijklmnopqrstuvwxyz-ABCDEFGHIJKLMNOPQRSTUVWXYZ-0123456789',
  Testing__DisableBackgroundJobs: 'true'
};

function run(command, args, allowFailure = false) {
  return new Promise((resolveRun, rejectRun) => {
    const child = spawn(command, args, {
      cwd: root,
      env: testEnvironment,
      stdio: 'inherit'
    });

    child.on('error', rejectRun);
    child.on('close', (code) => {
      if (code === 0 || allowFailure) resolveRun();
      else rejectRun(new Error(`${command} ${args.join(' ')} exited with code ${code}`));
    });
  });
}

try {
  await run('docker', ['compose', '-f', composeFile, 'up', '-d', '--wait']);
  await run('dotnet', [
    'ef', 'database', 'update',
    '--project', 'Hassa_Backend/Hassa_Backend.csproj',
    '--startup-project', 'Hassa_Backend/Hassa_Backend.csproj',
    '--configuration', 'Release'
  ]);
  // Invoke the local CLI through Node instead of npx.cmd, whose spawning behavior
  // is unreliable from Node on Windows.
  await run(process.execPath, [
    resolve(root, 'node_modules', '@playwright', 'test', 'cli.js'),
    'test',
    ...process.argv.slice(2)
  ]);
} finally {
  await run('docker', ['compose', '-f', composeFile, 'down', '-v'], true);
}
