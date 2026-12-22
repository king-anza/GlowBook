import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { copyFile, mkdir, mkdtemp, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';

test('production config accepts only a public HTTPS origin or explicit demo mode', async () => {
  const dir = await mkdtemp(join(tmpdir(), 'glow-config-'));
  try {
    const target = join(dir, 'scripts/configure-production.mjs');
    await mkdir(join(dir, 'scripts'));
    await mkdir(join(dir, 'src/environments'), { recursive: true });
    await copyFile(new URL('./configure-production.mjs', import.meta.url), target);
    const outputPath = join(dir, 'src/environments/environment.prod.ts');
    const run = (url = '', demo = '') => spawnSync(process.execPath, [target], {
      encoding: 'utf8',
      env: { ...process.env, GLOWBOOK_API_URL: url, GLOWBOOK_DEMO_MODE: demo },
    });
    for (const [url, demo] of [
      [], ['broken'], ['http://api.example.test'], ['https://api.example.test/v1'],
      ['https://user:pass@api.example.test'], ['https://api.example.test/?x=1'],
      ['https://api.example.test/#test'], ['https://localhost.'], ['https://api.localhost'],
      ['https://127.7.0.1'], ['https://127.1'], ['https://[::1]'],
      ['https://[::ffff:127.0.0.1]'], ['https://api.example.test', 'true'],
    ]) assert.equal(run(url, demo).status, 1, url);
    await assert.rejects(readFile(outputPath), { code: 'ENOENT' });
    assert.equal(run('https://api.example.test:8443/').status, 0);
    assert.match(await readFile(outputPath, 'utf8'), /apiUrl: "https:\/\/api\.example\.test:8443",/);
    assert.equal(run('', 'true').status, 0);
    assert.match(await readFile(outputPath, 'utf8'), /demoMode: true/);
  } finally {
    await rm(dir, { recursive: true, force: true });
  }
});
