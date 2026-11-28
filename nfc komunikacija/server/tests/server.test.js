import test from 'node:test';
import assert from 'node:assert/strict';
import WebSocket from 'ws';
import { createServer } from '../src/index.js';
import { MAX_BYTES, newRequestId } from '../src/protocol.js';

function peer(url) {
  const ws=new WebSocket(url);const messages=[];const waiters=[];
  ws.on('message',b=>{const m=JSON.parse(b.toString());messages.push(m);for(const w of [...waiters])if(w.predicate(m)){waiters.splice(waiters.indexOf(w),1);w.resolve(m);}});
  const wait=predicate=>new Promise((resolve,reject)=>{const found=messages.find(predicate);if(found)return resolve(found);const w={predicate,resolve};waiters.push(w);setTimeout(()=>{const i=waiters.indexOf(w);if(i>=0){waiters.splice(i,1);reject(Error('message timeout'));}},2500).unref();});
  return new Promise((resolve,reject)=>{ws.once('open',()=>resolve({ws,wait,send:m=>ws.send(JSON.stringify({protocolVersion:1,...m}))}));ws.once('error',reject);});
}

test('HTTP and WebSocket complete one correlated request, reject duplicates and invalid messages',async()=>{
  const {server,socket}=createServer();await new Promise(r=>server.listen(0,'127.0.0.1',r));
  const port=server.address().port;const url=`ws://127.0.0.1:${port}`;
  const page=await fetch(`http://127.0.0.1:${port}/`);assert.equal(page.status,200);assert.match(await page.text(),/NFC JSON Gateway/);
  const web=await peer(url),gateway=await peer(url);
  try {
    web.send({type:'HELLO',role:'WEB_CLIENT'});gateway.send({type:'HELLO',role:'GATEWAY',deviceId:'test-gateway'});
    await gateway.wait(m=>m.type==='HELLO');await web.wait(m=>m.type==='STATUS'&&m.gatewayConnected);
    const id=newRequestId(),payload={nested:[{a:null}],unicode:'Ćao 🚀'};
    web.send({type:'REQUEST',requestId:id,payload});
    assert.equal((await gateway.wait(m=>m.type==='REQUEST'&&m.requestId===id)).payloadText,JSON.stringify(payload));
    await web.wait(m=>m.type==='REQUEST_ACCEPTED'&&m.requestId===id);
    web.send({type:'REQUEST',requestId:newRequestId(),payload:{message:'blocked'}});
    await web.wait(m=>m.type==='ERROR'&&m.code==='REQUEST_ALREADY_ACTIVE');
    gateway.send({type:'REQUEST_DELIVERED',requestId:id});await web.wait(m=>m.type==='REQUEST_DELIVERED'&&m.requestId===id);
    gateway.send({type:'RESPONSE',requestId:id,payloadText:JSON.stringify({message:'zdravo'})});
    assert.equal((await gateway.wait(m=>m.type==='RESPONSE_RECEIVED'&&m.requestId===id)).duplicate,false);
    const returned=await web.wait(m=>m.type==='RESPONSE'&&m.requestId===id);
    assert.deepEqual(returned.payload,{message:'zdravo'});assert.equal(returned.payloadBytes,Buffer.byteLength('{"message":"zdravo"}'));
    gateway.send({type:'RESPONSE',requestId:id,payloadText:JSON.stringify({message:'zdravo'})});
    await gateway.wait(m=>m.type==='RESPONSE_RECEIVED'&&m.duplicate===true);
    assert.equal(socket.manager.active.state,'COMPLETED');
    gateway.send({type:'RESPONSE',requestId:newRequestId(),payloadText:'{}'});
    await gateway.wait(m=>m.type==='ERROR'&&m.code==='REQUEST_ID_MISMATCH');
    web.send({type:'REQUEST',requestId:newRequestId(),payload:{text:'x'.repeat(MAX_BYTES)}});
    await web.wait(m=>m.type==='ERROR'&&m.code==='PAYLOAD_TOO_LARGE');
    const rawId=newRequestId(),rawText='{\n  "message": "cao"\n}';
    web.send({type:'REQUEST',requestId:rawId,payloadText:rawText});
    assert.equal((await gateway.wait(m=>m.type==='REQUEST'&&m.requestId===rawId)).payloadText,rawText);
    gateway.send({type:'RESPONSE',requestId:rawId,payloadText:'{"message":"zdravo"}'});
    await web.wait(m=>m.type==='RESPONSE'&&m.requestId===rawId);
    gateway.ws.close();await web.wait(m=>m.type==='STATUS'&&m.gatewayConnected===false);
  } finally {web.ws.close();gateway.ws.close();await socket.close();await new Promise(r=>server.close(r));}
});

test('protocol rejects unsupported versions and invalid JSON',async()=>{
  const {server,socket}=createServer();await new Promise(r=>server.listen(0,'127.0.0.1',r));const web=await peer(`ws://127.0.0.1:${server.address().port}`);
  try{web.ws.send('{');await web.wait(m=>m.type==='ERROR'&&m.code==='INVALID_JSON');web.ws.send(JSON.stringify({type:'HELLO',role:'WEB_CLIENT',protocolVersion:99}));await web.wait(m=>m.type==='ERROR'&&m.code==='UNSUPPORTED_PROTOCOL_VERSION');}
  finally{web.ws.close();await socket.close();await new Promise(r=>server.close(r));}
});
