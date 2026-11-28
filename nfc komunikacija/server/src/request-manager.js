import { validatePayload, isUuid, envelope } from './protocol.js';

export class RequestManager {
  constructor() { this.active = null; }
  create(requestId, payload, owner, payloadText = JSON.stringify(payload)) {
    if (!isUuid(requestId)) throw new Error('INVALID_REQUEST_ID');
    validatePayload(payload);
    if (this.active && this.active.state !== 'COMPLETED' && this.active.state !== 'CANCELLED') throw new Error('REQUEST_ALREADY_ACTIVE');
    this.active = { requestId, payload, payloadText, owner, state: 'REQUEST_QUEUED', startedAt: Date.now(), response: null };
    return this.active;
  }
  delivered(requestId) {
    if (!this.active || this.active.requestId !== requestId) throw new Error('REQUEST_ID_MISMATCH');
    if (this.active.state === 'REQUEST_QUEUED') this.active.state = 'REQUEST_DELIVERED';
    return this.active;
  }
  response(requestId, payload, payloadBytes = null) {
    validatePayload(payload);
    if (!this.active || this.active.requestId !== requestId) throw new Error('REQUEST_ID_MISMATCH');
    if (this.active.state === 'COMPLETED') return { duplicate: true, active: this.active };
    this.active.response = payload;
    this.active.responseBytes = payloadBytes ?? Buffer.byteLength(JSON.stringify(payload),'utf8');
    this.active.state = 'COMPLETED';
    this.active.finishedAt = Date.now();
    return { duplicate: false, active: this.active };
  }
  cancel(requestId) {
    if (!this.active || this.active.requestId !== requestId) throw new Error('REQUEST_ID_MISMATCH');
    this.active.state = 'CANCELLED';
    return this.active;
  }
  snapshot() {
    const a = this.active;
    return a ? envelope('STATUS', a.requestId, undefined, { state:a.state, durationMs:a.finishedAt ? a.finishedAt-a.startedAt : null, response:a.response, responseBytes:a.responseBytes ?? null }) : envelope('STATUS', null, undefined, {state:'IDLE'});
  }
}
