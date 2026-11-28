import { randomUUID } from 'node:crypto';

export const VERSION = 1;
export const MAX_BYTES = 65536;
export const TYPES = new Set(['HELLO','REQUEST','REQUEST_ACCEPTED','REQUEST_DELIVERED','RESPONSE','RESPONSE_RECEIVED','STATUS','ERROR','PING','PONG']);
export const utf8Size = value => Buffer.byteLength(JSON.stringify(value), 'utf8');
export const isObject = value => value !== null && typeof value === 'object' && !Array.isArray(value);
export function validatePayload(payload) {
  if (!isObject(payload)) throw new Error('INVALID_JSON: payload must be a JSON object');
  if (utf8Size(payload) > MAX_BYTES) throw new Error('PAYLOAD_TOO_LARGE');
}
export function parseMessage(raw) {
  if (Buffer.byteLength(raw) > 2 * MAX_BYTES + 8192) throw new Error('PAYLOAD_TOO_LARGE');
  let message;
  try { message = JSON.parse(raw.toString()); } catch { throw new Error('INVALID_JSON'); }
  if (!isObject(message) || !TYPES.has(message.type)) throw new Error('INVALID_MESSAGE');
  if (message.protocolVersion !== VERSION) throw new Error('UNSUPPORTED_PROTOCOL_VERSION');
  return message;
}
export function envelope(type, requestId, payload, extra = {}) {
  return { protocolVersion: VERSION, type, requestId, timestamp: new Date().toISOString(), ...(payload === undefined ? {} : {payload}), ...extra };
}
export function newRequestId() { return randomUUID(); }
export function isUuid(value) { return typeof value === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i.test(value); }
