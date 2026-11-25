import http from 'node:http';
import type { AddressInfo } from 'node:net';

export interface TestResponse {
  status: number;
  headers: http.IncomingHttpHeaders;
  body: any;
}

export interface TestServer {
  port: number;
  call: (
    method: string,
    path: string,
    options?: { json?: unknown; raw?: string; headers?: Record<string, string> }
  ) => Promise<TestResponse>;
  close: () => Promise<void>;
}

/** Pone el servidor en un puerto libre y lo llama con node:http: fetch queda libre para simular la API principal */
export async function startTestServer(server: http.Server): Promise<TestServer> {
  await new Promise<void>((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address() as AddressInfo;

  return {
    port,
    call: (method, path, { json, raw, headers } = {}) =>
      new Promise((resolve, reject) => {
        const payload = raw ?? (json === undefined ? undefined : JSON.stringify(json));
        const req = http.request(
          {
            host: '127.0.0.1',
            port,
            method,
            path,
            agent: false,
            headers: { ...(payload === undefined ? {} : { 'Content-Type': 'application/json' }), ...headers },
          },
          (res) => {
            const chunks: Buffer[] = [];
            res.on('data', (chunk: Buffer) => chunks.push(chunk));
            res.on('end', () => {
              const text = Buffer.concat(chunks).toString('utf8');
              resolve({ status: res.statusCode ?? 0, headers: res.headers, body: text ? JSON.parse(text) : null });
            });
          }
        );
        req.on('error', reject);
        req.end(payload);
      }),
    close: () =>
      new Promise((resolve, reject) => {
        server.close((error) => (error ? reject(error) : resolve()));
        server.closeAllConnections();
      }),
  };
}

/** Envía la mitad del cuerpo y corta la conexión */
export function sendAndAbort(port: number, path: string): Promise<void> {
  return new Promise((resolve) => {
    const req = http.request({
      host: '127.0.0.1',
      port,
      method: 'POST',
      path,
      agent: false,
      headers: { 'Content-Type': 'application/json', 'Content-Length': '500' },
    });
    req.on('error', () => resolve());
    req.on('close', () => resolve());
    req.write('{"token":"');
    setTimeout(() => req.destroy(), 50);
  });
}
