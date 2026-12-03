// Read-only authorization checks against the local running stack. No tokens or credentials are printed.
import { readFile } from 'node:fs/promises';
import { randomBytes, randomUUID, createHash } from 'node:crypto';
import assert from 'node:assert/strict';

const api = process.env.REVEX_TEST_API_URL ?? 'http://localhost:8082';
const issuer = (process.env.REVEX_TEST_ISSUER ?? 'http://localhost:8081/realms/revex') + '/protocol/openid-connect';
const env = Object.fromEntries((await readFile(new URL('../.env', import.meta.url), 'utf8'))
  .split('\n').filter(line => /^[A-Z_]+=/.test(line)).map(line => {
    const at = line.indexOf('='); return [line.slice(0, at), line.slice(at + 1).trim().replace(/^['"]|['"]$/g, '')];
  }));
async function token(user, password, client = 'revex-desktop') {
  const redirect = client === 'revex-desktop' ? 'http://127.0.0.1:7890/' : 'http://localhost:3000/admin';
  const verifier = randomBytes(32).toString('base64url');
  const auth = new URL(issuer + '/auth');
  auth.search = new URLSearchParams({ client_id: client, redirect_uri: redirect,
    response_type: 'code', scope: 'openid', code_challenge_method: 'S256',
    code_challenge: createHash('sha256').update(verifier).digest('base64url') });
  const page = await fetch(auth, { redirect: 'manual' });
  const html = await page.text();
  const action = html.match(/<form[^>]*action="([^"]+)"/i)?.[1].replaceAll('&amp;', '&');
  assert.ok(action, 'Login form found');
  const cookie = page.headers.getSetCookie().map(value => value.split(';')[0]).join('; ');
  const logged = await fetch(action, { method: 'POST', redirect: 'manual', headers: { Cookie: cookie },
    body: new URLSearchParams({ username: user, password, credentialId: '' }) });
  const location = logged.headers.get('location');
  if (!location?.startsWith(redirect)) {
    const loginHtml = await logged.text();
    const loginError = loginHtml.match(/id="(?:input-error|kc-error-message)"[^>]*>([\s\S]*?)<\/span>/)?.[1]?.replace(/<[^>]+>/g, '').trim();
    throw new Error(`Test login failed for ${user}: HTTP ${logged.status}; ${loginError ?? 'no redirect'}`);
  }
  const code = new URL(location).searchParams.get('code');
  const response = await fetch(issuer + '/token', { method: 'POST', body: new URLSearchParams({
    grant_type: 'authorization_code', client_id: client, redirect_uri: redirect,
    code, code_verifier: verifier }) });
  assert.equal(response.status, 200);
  return (await response.json()).access_token;
}

const accounts = [
  { name: 'user', password: env.REVEX_USER_PASSWORD, role: 'revex-user', adminStatus: 403 },
  { name: 'moder', password: env.REVEX_MODERATOR_PASSWORD, role: 'revex-moderator', adminStatus: 403 },
  { name: 'admin', password: env.REVEX_ADMIN_PASSWORD, role: 'revex-administrator', adminStatus: 200 },
];
for (const client of ['revex-frontend', 'revex-desktop']) {
  for (const account of accounts) {
    const accessToken = await token(account.name, account.password, client);
    const claims = JSON.parse(Buffer.from(accessToken.split('.')[1], 'base64url').toString());
    assert.ok(claims.roles.includes(account.role), 'Missing API role for ' + account.name);
    assert.ok(claims.realm_access.roles.includes(account.role), 'Missing frontend role for ' + account.name);
    assert.ok(!claims.roles.some(role => ['user', 'moderator', 'administrator'].includes(role)), 'Legacy role in token');
    if (account.name === 'admin') {
      assert.ok(claims.roles.includes('revex-moderator') && claims.roles.includes('revex-user'), 'Missing inherited admin roles');
    }
    if (account.name === 'moder') assert.ok(claims.roles.includes('revex-user'), 'Missing inherited moderator role');
    const headers = { Authorization: 'Bearer ' + accessToken };
    assert.equal((await fetch(api + '/api/categories', { headers })).status, 200, 'Catalog read for ' + account.name);
    assert.equal((await fetch(api + '/api/desktop-releases', { headers })).status, account.adminStatus, 'Admin access for ' + account.name);
    console.log('PASS: ' + client + ' / ' + account.name + ': prefixed claims, inheritance, catalog and admin access');
  }
}
assert.equal((await fetch(api + '/api/desktop-releases')).status, 401);
console.log('PASS: anonymous admin access denied');
