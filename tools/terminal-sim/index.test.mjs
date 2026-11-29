import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { once } from 'node:events';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('./index.mjs', import.meta.url));
const secret = 'test-only-desk-key';

async function withServer(run) {
  const server = createServer((request, response) => {
    if (request.url !== '/api/terminal/me' || request.method !== 'GET') {
      response.writeHead(404).end();
      return;
    }
    if (request.headers['x-desk-key'] !== secret) {
      response.writeHead(401).end();
      return;
    }
    response.writeHead(200, { 'Content-Type': 'application/json' });
    response.end(JSON.stringify({
      institution: { name: 'Test ustanova' },
      desk: { name: 'Šalter 1' },
    }));
  });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  try {
    await run(`http://127.0.0.1:${server.address().port}`);
  } finally {
    server.close();
    await once(server, 'close');
  }
}

function execute(apiUrl, key) {
  return new Promise((resolve, reject) => {
    const child = spawn(process.execPath, [script, 'me'], {
      env: { ...process.env, TAPNI_API_URL: apiUrl, TAPNI_DESK_KEY: key },
    });
    let stdout = '';
    let stderr = '';
    child.stdout.setEncoding('utf8').on('data', (chunk) => { stdout += chunk; });
    child.stderr.setEncoding('utf8').on('data', (chunk) => { stderr += chunk; });
    child.on('error', reject);
    child.on('close', (code) => resolve({ code, stdout, stderr }));
  });
}

test('me prikazuje ustanovu i šalter za ispravan ključ', async () => {
  await withServer(async (url) => {
    const result = await execute(url, secret);
    assert.equal(result.code, 0);
    assert.match(result.stdout, /Ustanova: Test ustanova/);
    assert.match(result.stdout, /Šalter: Šalter 1/);
    assert.equal(result.stderr, '');
    assert.doesNotMatch(result.stdout, new RegExp(secret));
  });
});

test('me vraća grešku za pogrešan ključ bez otkrivanja ključa', async () => {
  await withServer(async (url) => {
    const result = await execute(url, 'wrong-test-only-key');
    assert.equal(result.code, 1);
    assert.match(result.stderr, /Neispravan ključ šaltera \(401\)/);
    assert.equal(result.stdout, '');
    assert.doesNotMatch(result.stderr, /wrong-test-only-key/);
  });
});
