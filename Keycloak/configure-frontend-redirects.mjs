// Add the configured local frontend redirects without replacing existing client settings.
// Credentials stay in memory; users, roles, grants and protocol mappers are preserved.
import { readFile } from 'node:fs/promises';
import assert from 'node:assert/strict';

const settings = Object.fromEntries((await readFile(new URL('../.env', import.meta.url), 'utf8'))
  .split('\n').filter(line => /^[A-Z_]+=/.test(line)).map(line => {
    const at = line.indexOf('=');
    return [line.slice(0, at), line.slice(at + 1).trim().replace(/^['"]|['"]$/g, '')];
  }));
const base = 'http://localhost:8081';
const login = await fetch(`${base}/realms/master/protocol/openid-connect/token`, {
  method: 'POST',
  body: new URLSearchParams({
    grant_type: 'password', client_id: 'admin-cli',
    username: settings.KEYCLOAK_ADMIN_USERNAME, password: settings.KEYCLOAK_ADMIN_PASSWORD,
  }),
});
assert.equal(login.status, 200, 'Local Keycloak administrator login failed');
const token = (await login.json()).access_token;
async function request(path, options = {}) {
  const response = await fetch(`${base}/admin/realms/revex/${path}`, {
    ...options,
    headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
  });
  assert.ok(response.ok, `Keycloak request failed: ${response.status}`);
  return response;
}

const clients = await (await request('clients?clientId=revex-frontend')).json();
assert.equal(clients.length, 1, 'Expected exactly one frontend client');
const path = `clients/${clients[0].id}`;
const current = await (await request(path)).json();
const desired = JSON.parse(await readFile(new URL('./revex-realm.json', import.meta.url), 'utf8'))
  .clients.find(client => client.clientId === 'revex-frontend');
const merge = (first = [], second = []) => [...new Set([...first, ...second])];
const logoutKey = 'post.logout.redirect.uris';
const logoutUris = merge(
  (current.attributes?.[logoutKey] || '').split('##').filter(Boolean),
  desired.attributes[logoutKey].split('##'),
);
await request(path, {
  method: 'PUT',
  body: JSON.stringify({
    ...current,
    redirectUris: merge(current.redirectUris, desired.redirectUris),
    webOrigins: merge(current.webOrigins, desired.webOrigins),
    attributes: { ...current.attributes, [logoutKey]: logoutUris.join('##') },
  }),
});
const saved = await (await request(path)).json();
for (const uri of desired.redirectUris) assert.ok(saved.redirectUris.includes(uri), `Missing redirect: ${uri}`);
for (const origin of desired.webOrigins) assert.ok(saved.webOrigins.includes(origin), `Missing origin: ${origin}`);
for (const uri of desired.attributes[logoutKey].split('##')) {
  assert.ok(saved.attributes[logoutKey].split('##').includes(uri), `Missing logout redirect: ${uri}`);
}
console.log('Local frontend login, logout redirects and web origins configured and verified.');
