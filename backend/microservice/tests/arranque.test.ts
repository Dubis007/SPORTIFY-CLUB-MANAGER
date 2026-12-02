import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import crypto from 'node:crypto';
import net from 'node:net';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');

function freePort(): Promise<number> {
  return new Promise((resolve, reject) => {
    const probe = net.createServer();
    probe.on('error', reject);
    probe.listen(0, '127.0.0.1', () => {
      const { port } = probe.address() as net.AddressInfo;
      probe.close(() => resolve(port));
    });
  });
}

/** Arranca el microservicio en modo producción y espera a que avise que atiende o a que se cierre */
function start(service: string, env: Record<string, string>) {
  const { JWT_SECRET: _omitido, ...inherited } = process.env;
  const child = spawn(process.execPath, ['--import', 'tsx', `${service}/endpoint.ts`], {
    cwd: root,
    env: { ...inherited, NODE_ENV: 'production', ...env },
  });
  let output = '';
  const result = new Promise<{ started: boolean; code: number | null; output: string }>((resolve) => {
    const read = (chunk: Buffer) => {
      output += chunk.toString('utf8');
      if (output.includes('activo en')) resolve({ started: true, code: null, output });
    };
    child.stdout.on('data', read);
    child.stderr.on('data', read);
    child.on('close', (code) => resolve({ started: false, code, output }));
  });
  return { result, stop: () => child.kill() };
}

describe('Arranque de los microservicios', () => {
  for (const [service, variable] of [
    ['microservicio1', 'MS1_PORT'],
    ['microservicio2', 'MS2_PORT'],
  ]) {
    it(`${service} atiende en el puerto configurado`, async () => {
      const port = await freePort();
      const { result, stop } = start(service, {
        [variable]: String(port),
        JWT_SECRET: crypto.randomBytes(48).toString('base64'),
      });
      try {
        const { started, output } = await result;
        assert.ok(started, output);
        const res = await fetch(`http://127.0.0.1:${port}/health`);
        assert.equal(res.status, 200);
        assert.equal(((await res.json()) as { port: number }).port, port);
      } finally {
        stop();
      }
    });
  }

  for (const [service, variable] of [
    ['microservicio1', 'MS1_PORT'],
    ['microservicio2', 'MS2_PORT'],
  ]) {
    it(`${service} no arranca en producción sin un secreto propio`, async () => {
      const { result, stop } = start(service, { [variable]: String(await freePort()) });
      try {
        const { started, code, output } = await result;
        assert.equal(started, false);
        assert.notEqual(code, 0);
        assert.match(output, /Falta JWT_SECRET/);
      } finally {
        stop();
      }
    });
  }
});
