import assert from 'node:assert/strict';
import { mkdtemp, readFile, readdir, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { updateBadges } from './download-badges.mjs';

const asset = (id, count) => ({ id, state: 'uploaded', download_count: count });
const release = (...assets) => ({ draft: false, assets });

test('sum all public attachments across pages and retain the last valid badges on failure', async t => {
  const folder = await mkdtemp(join(tmpdir(), 'clearbar-badges-'));
  t.after(() => rm(folder, { recursive: true, force: true }));
  const first = Array.from({ length: 100 }, (_, id) => release(asset(id, 1)));
  const second = [release(asset(100, 2), asset(101, 3)), { draft: true, assets: [asset(102, 42)] }];
  await updateBadges(folder, async page => [first, second][page - 1]);
  const files = await readdir(folder);
  assert.equal(files.length, 12);
  const snapshot = () => Promise.all(files.map(name => readFile(join(folder, name), 'utf8')));
  const before = await snapshot();
  for (const badge of before) assert.match(badge, /: 105<\/title>/);

  for (const bad of [[], 'invalid', [release(asset(100, 'invalid'))], [release(asset(1, 400))],
    [release(asset(100, -1))], [{ draft: false }]]) {
    await assert.rejects(updateBadges(folder, async page => page === 1 ? first : bad));
  }
  await assert.rejects(updateBadges(folder, async () => { throw new Error('offline'); }));
  assert.deepEqual(await snapshot(), before);
  await updateBadges(folder, async () => [release(asset(1, 106))]);
  for (const badge of await snapshot()) assert.match(badge, /: 106<\/title>/);
});
