const mysql = require('mysql2/promise');

const defaultConnection = 'Server=127.0.0.1;Port=3307;Database=OJunnySyS_E2ETests;User ID=root;Password=;Allow User Variables=True';

module.exports = async function resetDedicatedE2eDatabase() {
  const values = Object.fromEntries((process.env.OJUNNYSYS_E2E_CONNECTION || defaultConnection)
    .split(';')
    .map(part => part.trim())
    .filter(Boolean)
    .map(part => {
      const separator = part.indexOf('=');
      return [part.slice(0, separator).trim().toLowerCase(), part.slice(separator + 1).trim()];
    }));

  const host = values.server || values['data source'] || values.host;
  const database = values.database || values['initial catalog'];
  const user = values['user id'] || values.uid || values.user;
  const port = Number(values.port || 3307);

  if (!['localhost', '127.0.0.1', '::1'].includes(host?.toLowerCase())) {
    throw new Error('Playwright E2E solo puede preparar una base MySQL local dedicada.');
  }
  if (!/^OJunnySyS_(?:E2E|Integration)Tests$/i.test(database || '') || /prod|production|live/i.test(database || '')) {
    throw new Error('La base E2E debe llamarse exactamente OJunnySyS_E2ETests u OJunnySyS_IntegrationTests.');
  }
  if (!user || !Number.isInteger(port) || port < 1 || port > 65535) {
    throw new Error('OJUNNYSYS_E2E_CONNECTION debe incluir servidor, puerto, base dedicada y usuario MySQL.');
  }

  const connection = await mysql.createConnection({
    host,
    port,
    user,
    password: values.password || '',
    connectTimeout: 10_000,
  });

  try {
    const quotedDatabase = `\`${database}\``;
    await connection.query(`DROP DATABASE IF EXISTS ${quotedDatabase}`);
    await connection.query(`CREATE DATABASE ${quotedDatabase} CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci`);
    console.log(`MySQL E2E aislado y limpio: ${database}`);
  } finally {
    await connection.end();
  }
};
