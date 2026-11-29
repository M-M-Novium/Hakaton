import http from 'node:http';

const port = Number(process.env.TAPNI_TEST_PORT || 8080);
const expectedKey = process.env.TAPNI_TEST_DESK_KEY || 'tapni-test-only-key';

const server = http.createServer((request, response) => {
  if (request.method !== 'GET' || request.url !== '/api/terminal/me') {
    response.writeHead(404).end();
    return;
  }

  if (request.headers['x-desk-key'] !== expectedKey) {
    response.writeHead(401, { 'Content-Type': 'application/problem+json' });
    response.end(JSON.stringify({ title: 'Neispravan ključ', status: 401 }));
    return;
  }

  response.writeHead(200, { 'Content-Type': 'application/json' });
  response.end(JSON.stringify({
    desk: { id: '00000000-0000-0000-0000-000000000001', name: 'Test šalter' },
    institution: {
      id: '00000000-0000-0000-0000-000000000002',
      slug: 'test',
      name: 'Test ustanova – simulacija'
    }
  }));
});

server.listen(port, '0.0.0.0', () => {
  process.stdout.write(`Test API sluša na portu ${port}. Ključ nije prikazan.\n`);
});
