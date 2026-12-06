'use strict';
// Sunucuyu geçici veri dosyasıyla rastgele portta açar, temel akışı dener; hata varsa çıkış kodu 1.
const fs = require('fs');
const os = require('os');
const path = require('path');
const http = require('http');
const assert = require('assert');
const { createHash } = require('crypto');

const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'rt-friends-'));
process.env.DATA_FILE = path.join(dir, 'friends.json');
process.env.BASE_PATH = '/repairtown/api';
process.env.RATE_LIMIT = '1000';
process.env.FUNNEL_ENABLED = '1';
process.env.MODERATION_ADMIN_TOKEN = 'selftest-moderation-token-only-not-production';
const { createServer, load, flush, funnelSummary } = require('./server');

let port = 0;
function call(method, route, body, headers) {
  return new Promise((resolve, reject) => {
    const data = body === undefined ? null : typeof body === 'string' ? body : JSON.stringify(body);
    const req = http.request({ host: '127.0.0.1', port, method, path: '/repairtown/api' + route,
      headers: Object.assign({ 'Content-Type': 'application/json' }, data ? { 'Content-Length': Buffer.byteLength(data) } : {}, headers || {}) }, (res) => {
      let text = '';
      res.on('data', (c) => { text += c; });
      res.on('end', () => {
        try {
          const html = (res.headers['content-type'] || '').startsWith('text/html');
          resolve({ status: res.statusCode, body: html ? text : JSON.parse(text), headers: res.headers });
        } catch (e) { reject(e); }
      });
    });
    req.on('error', reject);
    if (data) req.write(data);
    req.end();
  });
}

async function main() {
  load();
  const server = createServer();
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  port = server.address().port;
  try {
    assert.strictEqual((await call('GET', '/v1/health')).status, 200);
    // The store listing needs a public privacy page; it is HTML, so it bypasses the JSON helper.
    const privacyPage = await new Promise((resolve, reject) => {
      require('http').get({ host: '127.0.0.1', port, path: '/repairtown/api/privacy' }, (res) => {
        let text = '';
        res.on('data', (c) => { text += c; });
        res.on('end', () => resolve({ status: res.statusCode, type: res.headers['content-type'], text }));
      }).on('error', reject);
    });
    assert.strictEqual(privacyPage.status, 200);
    assert.ok(/text\/html/.test(privacyPage.type));
    assert.ok(privacyPage.text.includes('Gizlilik Politikası') && privacyPage.text.includes('Privacy Policy'));
    assert.deepStrictEqual((await call('POST', '/v1/diag', { build: 'selftest', step: 'boot-test' })).body, { ok: true });

    const sample = { run: 'a'.repeat(32), minute: 0, tutorial: 1, firstBench: false, firstShift: false };
    const report = (payload) => call('POST', '/v1/funnel', payload);
    assert.strictEqual((await report({ ...sample, minute: 11 })).status, 400);
    assert.strictEqual((await report(sample)).status, 200);
    assert.strictEqual((await report({ ...sample, minute: 8, tutorial: 10, firstBench: true })).status, 200);
    assert.strictEqual((await report(sample)).status, 200);
    assert.strictEqual((await report({ ...sample, run: 'b'.repeat(32), minute: 2 })).status, 200);
    const funnel = funnelSummary();
    assert.deepStrictEqual(funnel.atLeastMinute, [2, 2, 2, 1, 1, 1, 1, 1, 1, 0, 0]);
    assert.deepStrictEqual([funnel.furthestTutorialStep[1], funnel.furthestTutorialStep[10], funnel.firstBench], [1, 1, 1]);

    const reg = async (device, name) => {
      const r = await call('POST', '/v1/register', { deviceId: device, name, city: 'İzmir' });
      assert.strictEqual(r.status, 200, 'register ' + JSON.stringify(r.body));
      assert.match(r.body.code, /^[A-HJ-NP-Z2-9]{6}$/);
      assert.match(r.body.token, /^[0-9a-f]{64}$/);
      return r.body;
    };
    const players = [];
    for (let i = 0; i < 4; i++) players.push(await reg('device-test-' + i, 'Oyuncu ' + i + '\u0007 uzun isim deneme'));
    const [a, b, c, d] = players;
    const again = await reg('device-test-0', 'x');
    assert.strictEqual(again.playerId, a.playerId, 'aynı cihaz aynı oyuncu');
    assert.strictEqual(again.token, a.token);
    assert.match(again.name, /^RT-[A-F0-9]{6}$/);

    assert.strictEqual((await call('POST', '/v1/profile', { token: a.token, name: '  Usta Ali  ', city: 'Ege' })).body.name, a.name);
    assert.strictEqual((await call('GET', '/v1/friends?token=' + 'f'.repeat(64))).status, 401);
    assert.strictEqual((await call('POST', '/v1/friends/add', { token: a.token, code: a.code })).body.error, 'self');
    assert.strictEqual((await call('POST', '/v1/friends/add', { token: a.token, code: 'ZZZZZZ' })).status, 404);
    for (const other of [b, c, d]) assert.strictEqual((await call('POST', '/v1/friends/add', { token: a.token, code: other.code.toLowerCase() })).status, 200);
    assert.strictEqual((await call('POST', '/v1/friends/add', { token: b.token, code: a.code })).body.error, 'already_friends');

    const list = await call('GET', '/v1/friends?token=' + a.token);
    assert.strictEqual(list.body.friends.length, 3);
    assert.ok(list.body.friends.every((f) => f.canGiftToday));
    const viaHeader = await call('GET', '/v1/friends', undefined, { Authorization: 'Bearer ' + b.token });
    assert.strictEqual(viaHeader.body.friends[0].name, a.name, 'sistem etiketi');
    assert.strictEqual(viaHeader.body.friends[0].city, '');

    const rank = (token, score) => call('POST', '/v1/conveyor/leaderboard', { token, score });
    assert.strictEqual((await rank('f'.repeat(64), 30)).status, 401);
    assert.strictEqual((await rank(a.token, -1)).status, 400);
    assert.strictEqual((await rank(a.token, 1101)).status, 400);
    assert.strictEqual((await rank(b.token, 73)).status, 200);
    assert.strictEqual((await rank(a.token, 41)).status, 200);
    const ranked = (await rank(a.token, 22)).body.scores;
    assert.deepStrictEqual(ranked.map((row) => row.score), [73, 41]);
    assert.ok(ranked.every((row) => Object.keys(row).sort().join(',') === 'name,score'));
    assert.deepStrictEqual((await rank(c.token, 0)).body.scores.map((row) => row.score), [41]);

    let s = await call('POST', '/v1/gifts/send', { token: a.token, playerId: b.playerId });
    assert.deepStrictEqual([s.body.sentToday, s.body.bonusEarned], [1, false]);
    assert.strictEqual((await call('POST', '/v1/gifts/send', { token: a.token, playerId: b.playerId })).body.error, 'already_sent');
    s = await call('POST', '/v1/gifts/send', { token: a.token, playerId: c.playerId });
    s = await call('POST', '/v1/gifts/send', { token: a.token, playerId: d.playerId });
    assert.deepStrictEqual([s.body.sentToday, s.body.bonusEarned], [3, true]);
    assert.strictEqual((await call('GET', '/v1/friends?token=' + a.token)).body.friends.some((f) => f.canGiftToday), false);
    assert.strictEqual((await call('POST', '/v1/gifts/send', { token: c.token, playerId: b.playerId })).body.error, 'not_friend');
    assert.strictEqual((await call('POST', '/v1/gifts/send', { token: b.token, playerId: a.playerId })).body.bonusEarned, false);

    const pending = await call('GET', '/v1/gifts?token=' + b.token);
    assert.strictEqual(pending.body.gifts.length, 1);
    assert.strictEqual(pending.body.gifts[0].fromName, a.name);
    assert.strictEqual((await call('POST', '/v1/gifts/claim', { token: b.token, max: 10 })).body.count, 1);
    assert.strictEqual((await call('POST', '/v1/gifts/claim', { token: b.token })).body.count, 0);

    assert.strictEqual((await call('POST', '/v1/friends/remove', { token: d.token, playerId: a.playerId })).status, 200);
    assert.strictEqual((await call('GET', '/v1/friends?token=' + a.token)).body.friends.length, 2);
    assert.strictEqual((await call('GET', '/v1/gifts?token=' + d.token)).body.gifts.length, 0, 'silinen arkadaşın hediyesi düşer');

    assert.strictEqual((await call('POST', '/v1/profile', '{"token":"' + 'x'.repeat(5000) + '"}')).status, 413);
    assert.strictEqual((await call('POST', '/v1/profile', '{bozuk')).status, 400);

    flush();
    const saved = JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8'));
    assert.strictEqual(Object.keys(saved.players).length, 4, 'veri diske yazılmalı');
    assert.ok(!JSON.stringify(saved).includes('device-test-0'), 'ham cihaz kimliği saklanmamalı');
    const deletionPage = await call('GET', '/delete-account');
    assert.strictEqual(deletionPage.status, 200);
    assert.match(deletionPage.body, /Repair Town Tycoon/);
    assert.match(deletionPage.body, /method="post"/);
    assert.strictEqual(deletionPage.headers['cache-control'], 'no-store');
    const remove = (token, confirm) => call('POST', '/v1/account/delete', { confirm }, { Authorization: 'Bearer ' + token });
    assert.strictEqual((await remove(a.token, false)).status, 400);
    assert.strictEqual((await call('POST', '/v1/account/delete', { confirm: true, token: a.token })).status, 401);
    const rename = fs.renameSync;
    try {
      fs.renameSync = (from, to) => {
        if (to === process.env.DATA_FILE) throw new Error('fixture write failure');
        return rename(from, to);
      };
      assert.strictEqual((await remove(a.token, true)).status, 503);
      assert.strictEqual((await call('GET', '/v1/friends', undefined, { Authorization: 'Bearer ' + a.token })).status, 200);
    } finally {
      fs.renameSync = rename;
    }
    assert.deepStrictEqual((await remove(a.token, true)).body, { ok: true });
    assert.strictEqual((await remove(a.token, true)).status, 401);
    assert.strictEqual((await call('GET', '/v1/friends', undefined, { Authorization: 'Bearer ' + a.token })).status, 401);
    assert.strictEqual((await call('POST', '/v1/friends/add', { token: b.token, code: a.code })).status, 404);
    assert.deepStrictEqual((await rank(b.token, 0)).body.scores.map((x) => x.score), [73]);

    const afterDelete = JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8'));
    assert.strictEqual(Object.keys(afterDelete.players).length, 3);
    assert.ok(!Object.values(afterDelete.byDevice).includes(a.playerId));
    assert.ok(!Object.values(afterDelete.byCode).includes(a.playerId));
    assert.ok(!Object.values(afterDelete.byToken).includes(a.playerId));
    assert.ok(Object.values(afterDelete.players).every((player) => !player.friends.includes(a.playerId)));
    assert.ok(Object.values(afterDelete.gifts).every((gift) => gift.from !== a.playerId && gift.to !== a.playerId));
    assert.ok(Object.keys(afterDelete.sends).every((id) => !id.split('|').includes(a.playerId)));
    assert.ok(!afterDelete.daily[a.playerId]);

    const webDelete = (key, confirmation) => call('POST', '/delete-account',
      new URLSearchParams({ deletionCode: key, confirm: confirmation }).toString(),
      { 'Content-Type': 'application/x-www-form-urlencoded' });
    const key = createHash('sha256').update('rt-delete:' + b.token).digest('hex');
    assert.strictEqual((await webDelete(key, 'no')).status, 400);
    assert.strictEqual((await webDelete(a.code, 'yes')).status, 400);
    assert.strictEqual((await webDelete('f'.repeat(64), 'yes')).status, 404);
    afterDelete.players[b.playerId].name = 'legacy player label';
    afterDelete.players[b.playerId].city = 'legacy town';
    fs.writeFileSync(process.env.DATA_FILE, JSON.stringify(afterDelete));
    load(); // rebuild the web-key index and scrub old profile fields
    flush();
    const migrated = JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8'));
    assert.strictEqual(migrated.players[b.playerId].name, undefined);
    assert.strictEqual(migrated.players[b.playerId].city, undefined);
    assert.strictEqual((await webDelete(key, 'yes')).status, 200);
    assert.strictEqual((await webDelete(key, 'yes')).status, 404);
    assert.strictEqual((await rank(b.token, 0)).status, 401);

    const newAccount = await reg('device-test-0', 'New account');
    assert.notStrictEqual(newAccount.playerId, a.playerId);
    assert.notStrictEqual(newAccount.token, a.token);
    const add = (me, other) => call('POST', '/v1/friends/add', { token: me.token, code: other.code });
    const friendAction = (action, me, other) =>
      call('POST', '/v1/friends/' + action, { token: me.token, playerId: other.playerId, reason: 'unwanted_interaction' });
    const friends = (player) => call('GET', '/v1/friends', undefined, { Authorization: 'Bearer ' + player.token });
    const moderationHeaders = { Authorization: 'Bearer ' + process.env.MODERATION_ADMIN_TOKEN };
    assert.strictEqual((await call('GET', '/community-rules')).status, 200);
    assert.strictEqual((await add(newAccount, d)).status, 200);
    assert.strictEqual((await friendAction('report', newAccount, d)).status, 200);
    assert.strictEqual((await friendAction('report', newAccount, d)).status, 200);
    assert.strictEqual((await call('GET', '/v1/moderation/reports', undefined, { Authorization: 'Bearer ' + newAccount.token })).status, 401);
    const reports = await call('GET', '/v1/moderation/reports', undefined, moderationHeaders);
    assert.strictEqual(reports.body.reports.length, 1);
    assert.strictEqual(reports.body.reports[0].playerId, d.playerId);
    assert.strictEqual((await friendAction('block', newAccount, d)).status, 200);
    assert.strictEqual((await friends(newAccount)).body.blocked[0].playerId, d.playerId);
    assert.strictEqual((await add(newAccount, d)).status, 409);
    assert.strictEqual((await add(d, newAccount)).status, 409);
    assert.strictEqual((await friendAction('unblock', newAccount, d)).status, 200);
    assert.strictEqual((await add(d, newAccount)).status, 200);
    assert.strictEqual((await call('POST', '/v1/moderation/resolve', { id: reports.body.reports[0].id, action: 'restrict' }, moderationHeaders)).status, 200);
    assert.strictEqual((await friends(d)).body.error, 'friends_restricted');
    assert.strictEqual((await friends(newAccount)).body.friends.length, 0);
    assert.strictEqual((await remove(d.token, true)).status, 200);
    flush();
    const finalData = JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8'));
    assert.ok(!Object.values(finalData.reports).some(row => row.from === d.playerId || row.to === d.playerId));
    assert.ok(!JSON.stringify(finalData.players).includes('Usta Ali'));
    console.log('selftest: TAMAM');
  } finally {
    server.close();
    fs.rmSync(dir, { recursive: true, force: true });
  }
}

main().then(() => process.exit(0), (error) => { console.error('selftest: HATA - ' + error.message); process.exit(1); });
