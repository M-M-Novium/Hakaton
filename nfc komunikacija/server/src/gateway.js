import { EventEmitter } from 'node:events';
import { newRequestId, envelope, validatePayload } from './protocol.js';

export class Gateway extends EventEmitter {
  constructor(send) { super(); this.send = send; this.pending = new Map(); }
  sendRequest(payload) {
    validatePayload(payload);
    const requestId = newRequestId();
    const promise = new Promise((resolve,reject) => this.pending.set(requestId,{resolve,reject}));
    try { this.send(envelope('REQUEST',requestId,payload)); } catch(e) { this.pending.delete(requestId); throw e; }
    return {requestId,promise};
  }
  acceptResponse(message) {
    const pending = this.pending.get(message.requestId);
    if (!pending) return false;
    validatePayload(message.payload);
    this.pending.delete(message.requestId);
    pending.resolve(message.payload);
    this.emit('response', message);
    return true;
  }
  reject(requestId, reason) { const p=this.pending.get(requestId); if(p){this.pending.delete(requestId);p.reject(new Error(reason));} }
}
