import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { once } from 'node:events';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const script = fileURLToPath(new URL('./index.mjs', import.meta.url));
const submissionFile = fileURLToPath(new URL('../../contracts/examples/submission.json', import.meta.url));
const secret = 'test-only-desk-key';

async function withServer(run, handler = (request, response) => {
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
  }) {
  const server = createServer(handler);
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  try {
    await run(`http://127.0.0.1:${server.address().port}`);
  } finally {
    server.close();
    await once(server, 'close');
  }
}

function execute(apiUrl, key, args = ['me']) {
  return new Promise((resolve, reject) => {
    const child = spawn(process.execPath, [script, ...args], {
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

test('submit šalje neizmenjen JSON sa ključem i prikazuje potvrdu bez vrednosti', async () => {
  let received;
  await withServer(async (url) => {
    const result = await execute(url, secret, ['submit', submissionFile]);
    assert.equal(result.code, 0);
    assert.deepEqual(JSON.parse(result.stdout), {
      http_status: 200,
      status: 'accepted',
      submission_id: '0193f2a5-2c10-7b4d-8e53-6f7081920314',
      received_at: '2026-11-29T09:02:41.118Z',
      duplicate: false,
    });
    assert.equal(result.stderr, '');
    assert.equal(received.method, 'POST');
    assert.equal(received.path, '/api/terminal/submissions');
    assert.equal(received.key, secret);
    assert.equal(received.contentType, 'application/json');
    assert.equal(received.body, await readFile(submissionFile, 'utf8'));
    assert.doesNotMatch(result.stdout, /Đorđe|Šćepanović|test-only-desk-key/);
  }, async (request, response) => {
    let body = '';
    for await (const chunk of request) body += chunk;
    received = {
      method: request.method,
      path: request.url,
      key: request.headers['x-desk-key'],
      contentType: request.headers['content-type'],
      body,
    };
    response.writeHead(200, { 'Content-Type': 'application/json' });
    response.end(JSON.stringify({
      status: 'accepted',
      submission_id: '0193f2a5-2c10-7b4d-8e53-6f7081920314',
      received_at: '2026-11-29T09:02:41.118Z',
      duplicate: false,
      values: { 'personal.first_name': 'Đorđe' },
    }));
  });
});

test('submit prikazuje samo kod i sporna polja za odbijanje', async () => {
  await withServer(async (url) => {
    const result = await execute(url, secret, ['submit', submissionFile]);
    assert.equal(result.code, 1);
    assert.equal(result.stdout, '');
    assert.deepEqual(JSON.parse(result.stderr), {
      http_status: 422,
      code: 'invalid_submission',
      fields: [{ key: 'personal.jmbg', reason: 'format' }],
    });
    assert.doesNotMatch(result.stderr, /SENSITIVE/);
  }, async (request, response) => {
    for await (const _ of request) { /* consume request */ }
    response.writeHead(422, { 'Content-Type': 'application/problem+json' });
    response.end(JSON.stringify({
      code: 'invalid_submission',
      fields: [{ key: 'personal.jmbg', reason: 'format', value: 'SENSITIVE' }],
    }));
  });
});

test('submit završava kodom 1 za pogrešan ključ', async () => {
  await withServer(async (url) => {
    const result = await execute(url, 'wrong-test-only-key', ['submit', submissionFile]);
    assert.equal(result.code, 1);
    assert.equal(result.stdout, '');
    assert.deepEqual(JSON.parse(result.stderr), { http_status: 401 });
    assert.doesNotMatch(result.stderr, /wrong-test-only-key/);
  }, async (request, response) => {
    for await (const _ of request) { /* consume request */ }
    response.writeHead(401).end();
  });
});
