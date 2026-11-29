#!/usr/bin/env node

const usage = 'Upotreba: node tools/terminal-sim/index.mjs me';

function requiredEnv(name) {
  const value = process.env[name]?.trim();
  if (!value) throw new Error(`Nedostaje promenljiva ${name}.`);
  return value;
}

function terminalUrl(value) {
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
  return new URL('/api/terminal/me', url);
}

async function main() {
  if (process.argv.length !== 3 || process.argv[2] !== 'me') {
    throw new Error(usage);
  }

  const url = terminalUrl(requiredEnv('TAPNI_API_URL'));
  const key = requiredEnv('TAPNI_DESK_KEY');
  let response;
  try {
    response = await fetch(url, {
      method: 'GET',
      headers: { 'X-Desk-Key': key },
      redirect: 'error',
      signal: AbortSignal.timeout(10_000),
    });
  } catch {
    throw new Error('Server nije dostupan.');
  }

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

main().catch((error) => {
  process.stderr.write(`${error.message}\n`);
  process.exitCode = 1;
});
