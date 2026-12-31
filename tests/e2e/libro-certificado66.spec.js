const { test, expect } = require('@playwright/test');
const { createHash, randomBytes, X509Certificate } = require('node:crypto');
const { spawnSync } = require('node:child_process');
const path = require('node:path');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ serviceWorkers: 'block', trace: 'off', screenshot: 'off', video: 'off',
  storageState: { cookies: [], origins: [] } });

function requireTrial(info, baseURL) {
  const env = process.env;
  // Los demás entornos no deben crear certificados ni recibir credenciales de prueba.
  test.skip(!/^cert66-[\w-]+$/.test(env.OJ66_RUN || ''), 'Requiere stage66 y un identificador de ensayo cert66-.');
  const db = env.OJUNNYSYS_E2E_CONNECTION || '';
  const connection = /^Server=127\.0\.0\.1;Port=(\d{4,5});Database=OJunnySyS_Libro_E2ETests;User ID=oj_trial;Password=[0-9a-f]{52};SslMode=Required;$/.exec(db);
  if (!connection || db !== env.ConnectionStrings__OjunnySyS || !/^http:\/\/127\.0\.0\.1:\d{4,5}$/.test(baseURL || '') ||
      [env.OJUNNYSYS_E2E_BASE_URL, env.ASPNETCORE_URLS, env.PublicBaseUrl].some(value => value !== baseURL) ||
      env.ASPNETCORE_ENVIRONMENT !== 'Development' || env.DOTNET_ENVIRONMENT !== 'Development' ||
      env.OJUNNYSYS_E2E_REUSE_SERVER !== '1' || env.Email__Smtp__Host !== '' || env.CardNet__Enabled !== 'false' ||
      env.OJUNNYSYS_E2E_SMTP_HOST || env.OJUNNYSYS_E2E_MANUAL_BILLING || env.OJUNNYSYS_E2E_SYNTHETIC_PLANS ||
      env.NO_PROXY !== '127.0.0.1' || [env.HTTP_PROXY, env.HTTPS_PROXY, env.ALL_PROXY].some(x => x !== 'http://127.0.0.1:1') ||
      info.config.configFile !== path.resolve(__dirname, '../../../qa/pw66.cjs') ||
      info.config.workers !== 1 || info.config.webServer || info.project.retries !== 0)
    throw new Error('Se exige stage66 aislado, la base efímera de dbbin, Development y conectores desactivados.');
  return new URL(baseURL);
}

async function localTraffic(context, local) {
  let fiscalAttempts = 0;
  await context.route('**/*', route => {
    const request = route.request();
    const url = new URL(request.url());
    const allowed = url.origin === local.origin && (request.method() === 'GET' ||
      (request.method() === 'POST' && ['/account/login', '/_blazor/negotiate', '/_blazor/disconnect'].includes(url.pathname)));
    if (allowed) return route.continue();
    if (/(^|\.)dgii\.gov\.do$/i.test(url.hostname)) fiscalAttempts++;
    return route.abort();
  });
  await context.routeWebSocket(url => !(url.protocol === 'ws:' && url.host === local.host && url.pathname === '/_blazor'),
    socket => { fiscalAttempts++; return socket.close(); });
  return () => expect(fiscalAttempts, 'Intentos del navegador contra DGII u otro WebSocket').toBe(0);
}

// El intérprete aislado recibe una contraseña aleatoria por stdin. No lee PFX, ficheros ni llaveros.
function testCertificate() {
  const script = `
from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.primitives.serialization import pkcs12
from datetime import datetime, timedelta, timezone
from secrets import token_hex
import sys
now = datetime.now(timezone.utc)
subject = x509.Name([x509.NameAttribute(x509.NameOID.COMMON_NAME, 'cert66-' + token_hex(8) + '.invalid')])
key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
cert = (x509.CertificateBuilder().subject_name(subject).issuer_name(subject)
        .public_key(key.public_key()).serial_number(x509.random_serial_number())
        .not_valid_before(now - timedelta(minutes=1)).not_valid_after(now + timedelta(minutes=30))
        .add_extension(x509.BasicConstraints(ca=False, path_length=None), critical=True)
        .sign(key, hashes.SHA256()))
der = cert.public_bytes(serialization.Encoding.DER)
pfx = pkcs12.serialize_key_and_certificates(b'qa.invalid', key, cert, None,
        serialization.BestAvailableEncryption(sys.stdin.buffer.read()))
sys.stdout.buffer.write(len(der).to_bytes(4, 'big') + der + pfx)
`;
  const pass = randomBytes(24).toString('hex');
  const generated = spawnSync('/usr/bin/python3', ['-I', '-B', '-c', script], {
    timeout: 15000, maxBuffer: 128 * 1024, env: {}, input: pass,
  });
  const bytes = generated.stdout;
  if (generated.error || generated.status !== 0 || !(bytes?.length > 4))
    throw new Error('Falta Python 3 con cryptography o falló la generación temporal.');
  try {
    const end = 4 + bytes.readUInt32BE();
    const cert = new X509Certificate(bytes.subarray(4, end));
    if (end >= bytes.length || !/^CN=cert66-[a-f0-9]{16}\.invalid$/.test(cert.subject) ||
        cert.issuer !== cert.subject || cert.ca || !cert.verify(cert.publicKey))
      throw new Error('Certificado de ensayo inesperado.');
    return { subject: cert.subject, pass, pfx: Buffer.from(bytes.subarray(end)),
      thumbprint: cert.fingerprint.replaceAll(':', '') };
  } finally {
    bytes.fill(0);
  }
}

// E32 sintético. El emisor y la secuencia son marcadores sin valor fiscal.
const syntheticE32 = `<ECF>
  <Encabezado>
    <Version>1.0</Version>
    <IdDoc>
      <TipoeCF>32</TipoeCF><eNCF>E320000000000</eNCF><IndicadorMontoGravado>0</IndicadorMontoGravado>
      <TipoIngresos>01</TipoIngresos><TipoPago>1</TipoPago>
      <TablaFormasPago><FormaDePago><FormaPago>1</FormaPago><MontoPago>118.00</MontoPago></FormaDePago></TablaFormasPago>
    </IdDoc>
    <Emisor>
      <RNCEmisor>000000000</RNCEmisor><RazonSocialEmisor>Ensayo local qa.invalid</RazonSocialEmisor>
      <DireccionEmisor>Dirección simulada</DireccionEmisor><Municipio>010100</Municipio>
      <Provincia>010000</Provincia><FechaEmision>01-01-2026</FechaEmision>
    </Emisor>
    <Comprador><RazonSocialComprador>Consumidor de prueba</RazonSocialComprador></Comprador>
    <Totales>
      <MontoGravadoTotal>100.00</MontoGravadoTotal><MontoGravadoI1>100.00</MontoGravadoI1>
      <ITBIS1>18</ITBIS1><TotalITBIS>18.00</TotalITBIS><TotalITBIS1>18.00</TotalITBIS1><MontoTotal>118.00</MontoTotal>
    </Totales>
  </Encabezado>
  <DetallesItems><Item>
    <NumeroLinea>1</NumeroLinea><IndicadorFacturacion>1</IndicadorFacturacion><NombreItem>Artículo de ensayo</NombreItem>
    <IndicadorBienoServicio>1</IndicadorBienoServicio><CantidadItem>1.00</CantidadItem>
    <PrecioUnitarioItem>100.00</PrecioUnitarioItem><MontoItem>100.00</MontoItem>
  </Item></DetallesItems>
  <FechaHoraFirma>01-01-2026 10:00:01</FechaHoraFirma>
</ECF>`;

const button = (page, name) => page.getByRole('button', { name, exact: true });
const settings = '/app/settings/electronic-invoicing';
const certification = '/app/settings/electronic-certification';

test('Fiscal local · A0272 A0273 A0257 · guardar PFX sintético y validar E32 sin transmisión', async ({ page, baseURL }, info) => {
  const local = requireTrial(info, baseURL);
  const assertLocal = await localTraffic(page.context(), local);
  await openLocalWorkspace(page, baseURL, settings);
  const environment = page.getByLabel(/Ambiente DGII/);
  const authorized = page.getByRole('checkbox', { name: /Confirmo que esta empresa/ });
  const input = page.getByLabel(/Certificado digital PKCS#12/);
  const password = page.getByLabel('Contraseña del certificado');
  const configured = page.getByText('Configuración guardada', { exact: true });
  const save = button(page, 'Guardar certificado');
  async function requireTestMode() {
    await expect(environment).toHaveValue('Test');
    await expect(authorized).not.toBeChecked();
  }
  await requireTestMode();
  await expect(configured).toHaveCount(0);
  await expect(button(page, 'Actualizar configuración')).toHaveCount(0);
  await expect(save).toBeDisabled();
  await expect(password).toHaveValue('');
  await expect(input).toHaveValue('');

  const fixture = testCertificate();
  const { thumbprint, subject } = fixture;
  try {
    await test.step('A0272 · comprobar el PFX antes de persistirlo', async () => {
      const name = 'certificado-qa.invalid.p12';
      await input.setInputFiles({ name, mimeType: 'application/x-pkcs12', buffer: fixture.pfx });
      await expect(page.getByText(name, { exact: true })).toBeVisible();
      await password.fill(fixture.pass);
      await password.press('Tab');
      const validate = button(page, 'Validar localmente');
      await expect(validate).toHaveAttribute('type', 'button');
      await validate.click();
      const result = page.getByRole('status').filter({ hasText: 'Certificado y firma verificados localmente' });
      await expect(result).toContainText('Titular (sujeto): ' + subject);
      await expect(result).toContainText('Entidad emisora: ' + subject);
      await expect(result).toContainText('XSD DGII e-CF32: válido · Firma XML: verificada');
      await expect(result).toContainText(thumbprint);
      await expect(configured).toHaveCount(0);
      assertLocal();
    });
    await test.step('A0273 · guardar exclusivamente el perfil de precertificación en la empresa desechable', async () => {
      await requireTestMode();
      await expect(configured).toHaveCount(0);
      await expect(save).toHaveAttribute('type', 'submit');
      await save.click();
      await expect(page.getByText('El certificado se validó y guardó cifrado para esta empresa.', { exact: true })).toBeVisible();
      await expect(password).toHaveValue('');
      await Promise.all([waitForInteractiveRender(page), page.reload()]);
      await expect(configured).toBeVisible();
      await requireTestMode();
      await expect(page.getByText(thumbprint, { exact: true })).toBeVisible();
      await expect(password).toHaveValue('');
      await expect(input).toHaveValue('');
      await expect(button(page, 'Actualizar configuración')).toBeDisabled();
      assertLocal();
    });
  } finally {
    fixture.pfx.fill(0);
    fixture.pass = '';
  }

  await test.step('A0257 · validar XML y firma local con envío deshabilitado e historial vacío', async () => {
    await Promise.all([waitForInteractiveRender(page), page.goto(certification)]);
    const empty = page.getByText('Aún no se han enviado escenarios desde OJunnySyS.', { exact: true });
    const send = button(page, 'Validar y enviar a DGII');
    const validate = button(page, 'Validar XML y firma sin enviar');
    const type = page.getByLabel(/Tipo de documento fiscal/);
    await expect(page.getByText(/Ambiente actual: Precertificación\./)).toBeVisible();
    await expect(empty).toBeVisible();
    await expect(send).toBeDisabled();
    await expect(validate).toBeDisabled();
    await type.selectOption('32');
    await expect(type).toHaveValue('32');
    const xml = Buffer.from(syntheticE32, 'utf8');
    const digest = createHash('sha256').update(xml).digest('hex').toUpperCase().slice(0, 12);
    await page.getByLabel(/XML oficial del escenario/).setInputFiles({
      name: 'ensayo-qa.invalid.xml', mimeType: 'application/xml', buffer: xml,
    });
    await expect(validate).toBeEnabled();
    await expect(send).toBeDisabled();
    await expect(validate).toHaveAttribute('type', 'button');
    await validate.click();
    const result = page.getByRole('status').filter({ hasText: 'Validación local completada · E32' });
    await expect(result).toContainText('No se envió a DGII y el XML firmado no se guardó.');
    await expect(result).toContainText('Certificado ' + thumbprint);
    await expect(result).toContainText('SHA-256 ' + digest);
    await expect(send).toBeDisabled();
    await expect(empty).toBeVisible();
    await Promise.all([waitForInteractiveRender(page), page.reload()]);
    await expect(empty).toBeVisible();
    await expect(send).toBeDisabled();
    await expect(validate).toBeDisabled();
    await expect(result).toHaveCount(0);
    assertLocal();
  });
});
