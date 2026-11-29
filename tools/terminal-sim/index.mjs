#!/usr/bin/env node

import { readFile } from 'node:fs/promises';

const usage = 'Upotreba: node tools/terminal-sim/index.mjs me | submit <fajl>';

function requiredEnv(name) {
  const value = process.env[name]?.trim();
  if (!value) throw new Error(`Nedostaje promenljiva ${name}.`);
  return value;
}

function terminalUrl(value, path) {
  let url;
  try {
    url = new URL(value);
  } catch {
    throw new Error('TAPNI_API_URL mora biti osnovna HTTP ili HTTPS adresa servera.');
  }

  if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password ||
      url.pathname !== '/' || url.search || url.hash) {
    throw new Error('TAPNI_API_URL mora biti osnovna HTTP ili HTTPS adresa servera bez putanje.');
  }
  return new URL(path, url);
}

async function terminalRequest(url, key, method, body) {
  try {
    return await fetch(url, {
      method,
      headers: {
        'X-Desk-Key': key,
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      },
      body,
      redirect: 'error',
      signal: AbortSignal.timeout(10_000),
    });
  } catch {
    throw new Error('Server nije dostupan.');
  }
}

async function me(baseUrl, key) {
  const response = await terminalRequest(terminalUrl(baseUrl, '/api/terminal/me'), key, 'GET');

  if (response.status === 401) throw new Error('Neispravan ključ šaltera (401).');
  if (!response.ok) throw new Error(`Server je vratio HTTP ${response.status}.`);

  let identity;
  try {
    identity = await response.json();
  } catch {
    throw new Error('Server je vratio nečitljiv odgovor.');
  }
  const institution = identity?.institution?.name;
  const desk = identity?.desk?.name;
  if (typeof institution !== 'string' || !institution.trim() ||
      typeof desk !== 'string' || !desk.trim()) {
    throw new Error('Server je vratio nepotpun identitet terminala.');
  }

  process.stdout.write(`Ustanova: ${institution}\nŠalter: ${desk}\n`);
}

async function submit(baseUrl, key, filePath) {
  let body;
  try {
    body = await readFile(filePath);
  } catch {
    throw new Error('Fajl sa odgovorom nije dostupan.');
  }
  let submission;
  try {
    submission = JSON.parse(body.toString('utf8'));
  } catch {
    throw new Error('Fajl ne sadrži ispravan JSON.');
  }
  if (submission === null || typeof submission !== 'object' || Array.isArray(submission)) {
    throw new Error('Odgovor u fajlu mora biti JSON objekat.');
  }

  const response = await terminalRequest(terminalUrl(baseUrl, '/api/terminal/submissions'), key, 'POST', body);
  let data;
  try {
    data = await response.json();
  } catch {
    data = null;
  }

  // Only contract metadata is printed. The request's personal values and the desk key stay private.
  const output = { http_status: response.status };
  if (data && typeof data === 'object' && !Array.isArray(data)) {
    if (typeof data.status === 'string') output.status = data.status;
    if (typeof data.code === 'string') output.code = data.code;
    if (typeof data.submission_id === 'string') output.submission_id = data.submission_id;
    if (typeof data.received_at === 'string') output.received_at = data.received_at;
    if (typeof data.duplicate === 'boolean') output.duplicate = data.duplicate;
    if (Array.isArray(data.fields)) {
      output.fields = data.fields
        .filter((field) => field && typeof field.key === 'string' && typeof field.reason === 'string')
        .map((field) => ({ key: field.key, reason: field.reason }));
    }
  }
  const line = `${JSON.stringify(output, null, 2)}\n`;
  if (response.ok) process.stdout.write(line);
  else {
    process.stderr.write(line);
    process.exitCode = 1;
  }
}

async function main() {
  const [command, filePath] = process.argv.slice(2);
  if (!((command === 'me' && process.argv.length === 3) ||
        (command === 'submit' && process.argv.length === 4))) {
    throw new Error(usage);
  }
  const baseUrl = requiredEnv('TAPNI_API_URL');
  const key = requiredEnv('TAPNI_DESK_KEY');
  if (command === 'me') await me(baseUrl, key);
  else await submit(baseUrl, key, filePath);
}

main().catch((error) => {
  process.stderr.write(`${error.message}\n`);
  process.exitCode = 1;
});
