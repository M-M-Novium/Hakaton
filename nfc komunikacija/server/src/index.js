import http from 'node:http';
import { readFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
import { attachWebSocket } from './websocket-server.js';

const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../public');
const paths={'/':['index.html','text/html; charset=utf-8'],'/app.js':['app.js','text/javascript; charset=utf-8'],'/styles.css':['styles.css','text/css; charset=utf-8']};
export function createServer() {
  const server=http.createServer(async(req,res)=>{
    const entry=paths[new URL(req.url,'http://localhost').pathname];
    if(!entry){res.writeHead(404);res.end('Not found');return;}
    try {const data=await readFile(path.join(root,entry[0]));res.writeHead(200,{'content-type':entry[1],'cache-control':'no-store','x-content-type-options':'nosniff'});res.end(data);}
    catch{res.writeHead(500);res.end('Server error');}
  });
  const socket=attachWebSocket(server);
  return {server,socket};
}
if(process.argv[1] && path.resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  const port=Number(process.env.PORT ?? 8080);
  if(!Number.isInteger(port)||port<1||port>65535) throw new Error('Invalid PORT');
  const {server}=createServer();server.listen(port,'0.0.0.0',()=>console.log(`NFC gateway server: http://localhost:${port} (listening on 0.0.0.0)`));
}
