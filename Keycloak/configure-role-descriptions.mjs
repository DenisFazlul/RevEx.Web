// Apply descriptions from the startup realm import to the existing local realm.
// Role names, assignments and composite membership remain unchanged.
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

const realm = JSON.parse(await readFile(new URL('./revex-realm.json', import.meta.url), 'utf8'));
for (const name of ['revex-user', 'revex-moderator', 'revex-administrator']) {
  const desired = realm.roles.realm.find(role => role.name === name);
  assert.ok(desired?.description?.startsWith('RevEx:'), `Missing RevEx description: ${name}`);
  const path = `roles/${encodeURIComponent(name)}`;
  const current = await (await request(path)).json();
  const composites = await (await request(`${path}/composites`)).json();
  await request(path, { method: 'PUT', body: JSON.stringify({ ...current, description: desired.description }) });
  const saved = await (await request(path)).json();
  assert.equal(saved.description, desired.description);
  assert.equal(saved.id, current.id);
  assert.equal(saved.name, current.name);
  assert.equal(saved.composite, current.composite);
  const savedComposites = await (await request(`${path}/composites`)).json();
  assert.deepEqual(savedComposites.map(role => role.id).sort(), composites.map(role => role.id).sort());
  console.log(`${name}: ${saved.description}`);
}
