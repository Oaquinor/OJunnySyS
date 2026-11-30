const { spawn } = require('node:child_process');
const path = require('node:path');
const resetDatabase = require('./reset-database');

async function startServer() {
  await resetDatabase();

  const webAssembly = path.resolve(process.env.OJUNNYSYS_E2E_WEB_DLL
    || 'src/OJunnySyS.Web/bin/Release/net10.0/OJunnySyS.Web.dll');
  const server = spawn('dotnet', [webAssembly, '--urls', process.env.ASPNETCORE_URLS || 'http://127.0.0.1:5162'], {
    cwd: path.resolve('src/OJunnySyS.Web'),
    env: process.env,
    stdio: 'inherit',
  });

  const stopServer = () => server.kill();
  process.once('SIGINT', stopServer);
  process.once('SIGTERM', stopServer);
  server.once('exit', (code, signal) => process.exit(code ?? (signal ? 1 : 0)));
}

startServer().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
