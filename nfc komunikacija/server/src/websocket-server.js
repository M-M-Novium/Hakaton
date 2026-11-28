import { WebSocketServer, WebSocket } from 'ws';
import { parseMessage, envelope, validatePayload, isUuid, VERSION } from './protocol.js';
import { RequestManager } from './request-manager.js';

export function attachWebSocket(server, { onEvent = () => {} } = {}) {
  const wss = new WebSocketServer({server, maxPayload: 140000});
  const manager = new RequestManager();
  let gateway = null;
  const browsers = new Set();
  const send = (ws, obj) => { if (ws?.readyState === WebSocket.OPEN) ws.send(JSON.stringify(obj)); };
  const broadcast = obj => { for (const ws of browsers) send(ws,obj); };
  const status = () => broadcast(envelope('STATUS',manager.active?.requestId ?? null,undefined,{state:manager.active?.state ?? 'IDLE',gatewayConnected:!!gateway,gatewayId:gateway?.deviceId ?? null, response:manager.active?.response ?? null, responseBytes:manager.active?.responseBytes ?? null, durationMs:manager.active?.finishedAt ? manager.active.finishedAt-manager.active.startedAt : null}));
  const error = (ws, code, requestId=null) => send(ws,envelope('ERROR',requestId,undefined,{code,detail:code}));
  wss.on('connection', ws => {
    ws.isAlive=true; ws.role=null;
    ws.on('pong',()=>{ws.isAlive=true;});
    ws.on('message', raw => {
      let m;
      try { m=parseMessage(raw); } catch(e) { error(ws,e.message); return; }
      try {
        if (!ws.role) {
          if (m.type!=='HELLO' || !['GATEWAY','WEB_CLIENT'].includes(m.role)) throw new Error('HELLO_REQUIRED');
          ws.role=m.role;
          if(ws.role==='GATEWAY') {
            if(gateway && gateway!==ws) { gateway.close(4001,'new gateway'); }
            gateway=ws; ws.deviceId=typeof m.deviceId==='string' ? m.deviceId.slice(0,80) : 'gateway';
            const a=manager.active;
            if(a && a.state==='REQUEST_QUEUED') send(ws,envelope('REQUEST',a.requestId,undefined,{payloadText:a.payloadText}));
          } else browsers.add(ws);
          send(ws,envelope('HELLO',null,undefined,{role:'SERVER',gatewayConnected:!!gateway,deviceId:gateway?.deviceId ?? null}));
          status(); onEvent('connected',ws.role); return;
        }
        if(m.type==='PING') { send(ws,envelope('PONG',null)); return; }
        if(m.type==='PONG') return;
        if(ws.role==='WEB_CLIENT') {
          if(m.type==='REQUEST') {
            if(!gateway) throw new Error('GATEWAY_DISCONNECTED');
            let payload=m.payload, payloadText;
            if(typeof m.payloadText==='string') {
              if(Buffer.byteLength(m.payloadText,'utf8')>65536)throw new Error('PAYLOAD_TOO_LARGE');
              try{payload=JSON.parse(m.payloadText);}catch{throw new Error('INVALID_JSON');}
              payloadText=m.payloadText;
            }
            const a=manager.create(m.requestId,payload,ws,payloadText);
            send(ws,envelope('REQUEST_ACCEPTED',a.requestId));
            send(gateway,envelope('REQUEST',a.requestId,undefined,{payloadText:a.payloadText}));
            status(); return;
          }
          if(m.type==='STATUS' && m.action==='CANCEL') { manager.cancel(m.requestId); send(gateway,envelope('STATUS',m.requestId,undefined,{action:'CANCEL'})); status(); return; }
          if(m.type==='STATUS') { send(ws,manager.snapshot()); status(); return; }
          throw new Error('UNSUPPORTED_MESSAGE');
        }
        if(ws.role==='GATEWAY') {
          if(!isUuid(m.requestId) && m.type!=='STATUS') throw new Error('INVALID_REQUEST_ID');
          if(m.type==='REQUEST_ACCEPTED') { if(manager.active?.requestId!==m.requestId) throw new Error('REQUEST_ID_MISMATCH'); broadcast(m); return; }
          if(m.type==='REQUEST_DELIVERED') { manager.delivered(m.requestId); broadcast(m); status(); return; }
          if(m.type==='STATUS') { if(m.action==='CANCEL'){manager.cancel(m.requestId);status();}else broadcast(m); return; }
          if(m.type==='ERROR') { broadcast(m); return; }
          if(m.type==='RESPONSE') {
            let responsePayload=m.payload;
            if(typeof m.payloadText==='string') { try { responsePayload=JSON.parse(m.payloadText); } catch { throw new Error('INVALID_JSON'); } }
            const responseBytes=typeof m.payloadText==='string'?Buffer.byteLength(m.payloadText,'utf8'):Buffer.byteLength(JSON.stringify(responsePayload),'utf8');
            const {duplicate,active}=manager.response(m.requestId,responsePayload,responseBytes);
            send(ws,envelope('RESPONSE_RECEIVED',m.requestId,undefined,{duplicate}));
            if(!duplicate) { send(active.owner,envelope('RESPONSE',m.requestId,responsePayload,{payloadBytes:responseBytes})); broadcast(envelope('STATUS',m.requestId,undefined,{state:'COMPLETED',durationMs:active.finishedAt-active.startedAt})); }
            status(); return;
          }
          throw new Error('UNSUPPORTED_MESSAGE');
        }
      } catch(e) { error(ws,e.message,m.requestId ?? null); }
    });
    ws.on('close',()=>{ if(gateway===ws) gateway=null; browsers.delete(ws); status(); onEvent('disconnected',ws.role); });
    ws.on('error',()=>{});
  });
  const timer=setInterval(()=>{ for(const ws of wss.clients){if(!ws.isAlive){ws.terminate();continue;}ws.isAlive=false;ws.ping();} },15000);
  timer.unref();
  wss.on('close',()=>clearInterval(timer));
  return {wss,manager, get gateway(){return gateway;}, close:()=>new Promise(resolve=>{clearInterval(timer);wss.close(resolve);})};
}
