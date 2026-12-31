const { spawn, spawnSync } = require('node:child_process');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

// Solo run.py + stage66.py. No usar servidores configurados por el desarrollador.
function trial(baseURL) {
  const env = process.env;
  const conn = env.OJUNNYSYS_E2E_CONNECTION || '';
  const match = /^Server=127\.0\.0\.1;Port=([1-9]\d{3,4});Database=OJunnySyS_Libro_E2ETests;User ID=oj_trial;Password=([a-f0-9]{52});SslMode=Required;$/.exec(conn);
  if (env.OJ66_FIXTURE !== '1' || !match || match[0] !== conn || match[1] !== env.DB_PORT ||
      +match[1] < 1024 || +match[1] > 65535 || conn !== env.ConnectionStrings__OjunnySyS ||
      !/^http:\/\/127\.0\.0\.1:[1-9]\d{3,4}$/.test(baseURL) || baseURL !== env.OJUNNYSYS_E2E_BASE_URL ||
      env.OJUNNYSYS_E2E_REUSE_SERVER !== '1' || env.ASPNETCORE_ENVIRONMENT !== 'Development' ||
      env.OJUNNYSYS_E2E_LOCAL_INVITATIONS !== '1' || env.Email__Smtp__Host !== '' ||
      env.OJUNNYSYS_E2E_SMTP_HOST || env.CardNet__Enabled !== 'false') {
    throw new Error('Se requiere el ensayo local, efímero y sin correo de dbbin + stage66.');
  }

  const root = fs.realpathSync(path.resolve(__dirname, '../../../tool/dbbin'));
  const database = 'OJunnySyS_Libro_E2ETests';
  function client() {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), 'trial66-'));
    const file = path.join(directory, 'mysql.cnf');
    function dispose() {
      if (fs.existsSync(file)) fs.unlinkSync(file);
      fs.rmdirSync(directory);
    }
    try {
      fs.writeFileSync(file, '[client]\nuser=oj_trial\npassword=' + match[2] + '\n', { mode: 0o600, flag: 'wx' });
      return {
        bin: path.join(root, 'bin/mysql'),
        args: ['--defaults-file=' + file, '--protocol=TCP', '--host=127.0.0.1', '--port=' + match[1],
          '--ssl-mode=REQUIRED', '--connect-timeout=3', '--local-infile=0', '--skip-reconnect',
          '--batch', '--skip-column-names', '--unbuffered', database],
        options: { cwd: directory, env: { HOME: directory, MYSQL_HISTFILE: '/dev/null',
          MYSQL_TEST_LOGIN_FILE: path.join(directory, 'disabled'),
          LD_LIBRARY_PATH: root + '/lib/x86_64-linux-gnu:' + root + '/lib/mysql/private' } },
        dispose,
      };
    } catch (error) {
      dispose();
      throw error;
    }
  }
  function sql(statement) {
    const handle = client();
    try {
      const result = spawnSync(handle.bin, handle.args, {
        ...handle.options, input: statement + '\n', encoding: 'utf8', timeout: 9000,
      });
      if (result.status !== 0) throw new Error('Falló la operación aislada. Código ' +
        (result.stderr?.match(/ERROR \d+/)?.[0] || result.error?.code || 'no disponible'));
      return result.stdout.trim();
    } finally {
      handle.dispose();
    }
  }
  const [name, port, ip, user, tls, dir] = sql('SELECT DATABASE(), @@port, @@bind_address, CURRENT_USER(), @@require_secure_transport, @@datadir;').split('\t');
  if (name !== database || port !== match[1] || ip !== '127.0.0.1' || user !== 'oj_trial@127.0.0.1' ||
      tls !== '1' || !dir || !/^trial-[a-z0-9_]+\/data$/.test(path.relative(root, fs.realpathSync(dir)))) {
    throw new Error('MySQL no pertenece a la instancia de pruebas desechable.');
  }
  // Exclusivo del corredor de reintentos. El servidor limita cada espera a dos segundos.
  sql.withReadFailure = async (table, operation) => {
    if (!env.OJ66_RUN?.startsWith('retry66-') || !['Vacancies', 'CustomFieldDefinitions', 'Customers'].includes(table) ||
        sql('SELECT @@GLOBAL.lock_wait_timeout;') !== '2') {
      throw new Error('No es el ensayo de reintentos con límite de dos segundos.');
    }
    const handle = client();
    let child, closed;
    try {
      child = spawn(handle.bin, handle.args, { ...handle.options, timeout: 28000, killSignal: 'SIGKILL' });
      child.stderr.resume();
      child.stdin.on('error', () => {}); // close informa de salidas anticipadas del cliente.
      closed = new Promise(resolve => child.once('close', code => resolve(code)));
      const ready = new Promise((resolve, reject) => {
        let output = '';
        child.on('error', reject);
        child.stdout.on('data', part => {
          output += part;
          if (output.includes('READY66\n')) resolve();
        });
        child.once('close', () => reject(new Error('MySQL salió sin confirmar el bloqueo temporal.')));
      });
      child.stdin.write("LOCK TABLES " + table + " WRITE;\nSELECT 'READY66';\n");
      await ready;
      await operation();
      if (child.exitCode !== null || child.signalCode) throw new Error('El bloqueo local finalizó antes de tiempo.');
    } finally {
      try {
        if (child && closed) {
          if (child.stdin.writable) child.stdin.end('UNLOCK TABLES;\n');
          if (await closed !== 0) throw new Error('El cliente temporal se desconectó sin confirmar el cierre normal.');
        }
      } finally {
        handle.dispose();
      }
    }
  };
  return sql;
}

module.exports = { trial };
