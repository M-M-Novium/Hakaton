// Proverava ugovore u contracts/:
//   1. svaka šema u contracts/schemas je ispravna JSON Schema 2020-12;
//   2. svaki primer contracts/examples/<ime>[.<varijanta>].json prolazi šemu <ime>.schema.json;
//   3. svaka šema ima bar jedan primer;
//   4. pravila koja šema ne može da izrazi (usklađenost sa katalogom i među primerima).
//
//   node validate-contracts/index.mjs        (iz foldera tools/, posle `npm install`)

import { readFileSync, readdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

import Ajv2020 from 'ajv/dist/2020.js';
import addFormats from 'ajv-formats';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const schemasDir = join(root, 'contracts', 'schemas');
const examplesDir = join(root, 'contracts', 'examples');
const catalogDir = join(root, 'catalog');

const readJson = (path) => JSON.parse(readFileSync(path, 'utf8'));
const problems = [];
const passed = [];
const fail = (message) => problems.push(message);

// --- 1. šeme -----------------------------------------------------------------------------------
// strictRequired je isključen jer if/then u field-descriptor navodi `required` bez ponavljanja `properties`.
const ajv = new Ajv2020({ allErrors: true, strict: true, strictRequired: false, allowUnionTypes: true });
addFormats(ajv);

const schemaFiles = readdirSync(schemasDir).filter((name) => name.endsWith('.schema.json')).sort();
const schemas = new Map(); // ime -> šema
for (const file of schemaFiles) {
  const name = file.replace(/\.schema\.json$/, '');
  const schema = readJson(join(schemasDir, file));
  const expectedId = `urn:tapni:contracts:${name}:v1`;
  if (schema.$id !== expectedId) fail(`${file}: $id treba da bude ${expectedId}, a jeste ${schema.$id}`);
  schemas.set(name, schema);
  ajv.addSchema(schema);
}

const validators = new Map();
for (const [name, schema] of schemas) {
  try {
    validators.set(name, ajv.getSchema(schema.$id) ?? ajv.compile(schema));
  } catch (error) {
    fail(`${name}.schema.json: šema nije ispravna – ${error.message}`);
  }
}

// --- 2. i 3. primeri -----------------------------------------------------------------------------
const exampleFiles = readdirSync(examplesDir).filter((name) => name.endsWith('.json')).sort();
const examples = new Map(); // fajl -> sadržaj
const coveredSchemas = new Set();

for (const file of exampleFiles) {
  const data = readJson(join(examplesDir, file));
  examples.set(file, data);
  const name = file.split('.')[0];
  const validate = validators.get(name);
  if (!validate) {
    fail(`examples/${file}: nema šeme ${name}.schema.json`);
    continue;
  }
  coveredSchemas.add(name);
  if (validate(data)) {
    passed.push(`examples/${file} → ${name}.schema.json`);
  } else {
    fail(`examples/${file} ne prolazi ${name}.schema.json:\n    ${ajv.errorsText(validate.errors, { separator: '\n    ' })}`);
  }
}
for (const name of schemas.keys()) {
  if (!coveredSchemas.has(name)) fail(`${name}.schema.json nema nijedan primer u contracts/examples/`);
}

// --- 4. pravila van šeme --------------------------------------------------------------------------
const fieldTypes = readJson(join(catalogDir, 'field-types.json')).field_types;
const profileKeys = readJson(join(catalogDir, 'profile-keys.json')).profile_keys;
const catalogKeys = new Map(profileKeys.map((entry) => [entry.key, entry]));
const mvpTypes = fieldTypes.filter((entry) => entry.status === 'mvp').map((entry) => entry.type).sort();
const allTypes = new Set(fieldTypes.map((entry) => entry.type));

function check(description, condition, detail = '') {
  if (condition) passed.push(description);
  else fail(`${description}${detail ? ` – ${detail}` : ''}`);
}

function need(file) {
  const data = examples.get(file);
  if (!data) fail(`nedostaje primer examples/${file}`);
  return data;
}

// 4a. tipovi u field-descriptor su tačno MVP tipovi iz kataloga
const descriptorTypes = [...(schemas.get('field-descriptor')?.properties.type.enum ?? [])].sort();
check(
  'field-descriptor: tipovi su isti kao MVP tipovi u catalog/field-types.json',
  JSON.stringify(descriptorTypes) === JSON.stringify(mvpTypes),
  `šema: ${descriptorTypes.join(', ')}; katalog: ${mvpTypes.join(', ')}`,
);

const processFields = need('process-fields.json');
const submission = need('submission.json');
const receipt = need('submission-receipt.json');
const rejection = need('problem.invalid-submission.json');
const qr = need('qr-payload.json');
const analysis = need('analysis-result.json');

if (processFields) {
  // 4b. polja procesa: ključevi postoje u katalogu (ili su custom.<slug ustanove>.*), tipovi se slažu sa katalogom
  for (const field of processFields.fields) {
    if (field.key.startsWith('custom.')) {
      check(
        `process-fields: ${field.key} nosi oznaku ustanove`,
        field.key.startsWith(`custom.${processFields.institution.slug}.`),
      );
    } else {
      const entry = catalogKeys.get(field.key);
      check(`process-fields: ${field.key} postoji u katalogu`, Boolean(entry));
      if (entry) check(`process-fields: ${field.key} ima tip iz kataloga`, entry.type === field.type, `katalog: ${entry.type}, primer: ${field.type}`);
    }
  }
  const keys = processFields.fields.map((field) => field.key);
  check('process-fields: ključevi polja su jedinstveni', new Set(keys).size === keys.length);
}

if (processFields && submission) {
  // 4c. odgovor: samo tražena polja, sva obavezna, vrednosti po tipu
  const fieldsByKey = new Map(processFields.fields.map((field) => [field.key, field]));
  check('submission: isti proces kao process-fields', submission.process_id === processFields.process_id);
  check('submission: staje u 65.536 bajtova (NFC)', Buffer.byteLength(JSON.stringify(submission), 'utf8') <= 65536);
  for (const [key, value] of Object.entries(submission.values)) {
    const field = fieldsByKey.get(key);
    check(`submission: ${key} je traženo u procesu`, Boolean(field));
    if (!field) continue;
    const optionValues = new Set((field.options ?? []).map((option) => option.value));
    const ok =
      field.type === 'number' ? typeof value === 'number'
      : field.type === 'boolean' ? typeof value === 'boolean'
      : field.type === 'multiselect' ? Array.isArray(value) && value.every((item) => optionValues.has(item))
      : field.type === 'select' || field.type === 'radio' ? typeof value === 'string' && optionValues.has(value)
      : field.type === 'date' ? typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value)
      : typeof value === 'string';
    check(`submission: ${key} ima vrednost u obliku tipa ${field.type}`, ok);
    const pattern = catalogKeys.get(key)?.validation?.pattern ?? field.validation?.pattern;
    if (pattern && typeof value === 'string') check(`submission: ${key} poštuje pravilo formata`, new RegExp(pattern, 'u').test(value));
  }
  for (const field of processFields.fields.filter((item) => item.required)) {
    check(`submission: obavezno polje ${field.key} ima vrednost`, field.key in submission.values);
  }
}

// 4d. potvrda i odbijanje se odnose na isti odgovor
if (submission && receipt) check('submission-receipt: isti submission_id kao submission', receipt.submission_id === submission.submission_id);
if (submission && rejection) check('problem.invalid-submission: isti submission_id kao submission', rejection.submission_id === submission.submission_id);

// 4e. QR: tekst i raščlanjen oblik se slažu
if (qr) {
  const qrText = readFileSync(join(examplesDir, 'qr-payload.txt'), 'utf8').trim();
  try {
    const url = new URL(qrText);
    const parsed = {
      v: Number(url.searchParams.get('v')),
      server_url: url.searchParams.get('u'),
      process_id: url.searchParams.get('p'),
    };
    check('qr-payload.txt: počinje sa tapni://process', url.protocol === 'tapni:' && url.host === 'process');
    check('qr-payload.txt: raščlanjen tekst je isti kao qr-payload.json', JSON.stringify(parsed) === JSON.stringify(qr));
    if (processFields) check('qr-payload: isti proces kao process-fields', qr.process_id === processFields.process_id);
  } catch (error) {
    fail(`qr-payload.txt nije ispravan URI – ${error.message}`);
  }
}

// 4f. analysis-result: ključevi i tipovi iz kataloga, jedinstveni identifikatori
if (analysis) {
  const ids = analysis.fields.map((field) => field.id);
  check('analysis-result: identifikatori polja su jedinstveni', new Set(ids).size === ids.length);
  for (const field of analysis.fields) {
    check(`analysis-result: tip ${field.type} (${field.id}) postoji u katalogu`, allTypes.has(field.type));
    if (field.profile_key !== null) {
      check(`analysis-result: ${field.profile_key} (${field.id}) postoji u katalogu`, catalogKeys.has(field.profile_key));
    }
  }
}

// --- izveštaj ---------------------------------------------------------------------------------------
for (const line of passed) console.log(`  ok  ${line}`);
if (problems.length > 0) {
  console.error('');
  for (const problem of problems) console.error(`GREŠKA: ${problem}`);
  console.error(`\n${problems.length} grešaka, ${passed.length} provera prošlo.`);
  process.exit(1);
}
console.log(`\nSvi ugovori su ispravni: ${schemas.size} šema, ${exampleFiles.length} primera, ${passed.length} provera.`);
