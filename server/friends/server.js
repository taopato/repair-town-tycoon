'use strict';
// Repair Town arkadaş + hediye sunucusu. Bağımlılık yok: yalnız http, crypto, fs.
const http = require('http');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');
const privacy = require('./privacy');

const PORT = parseInt(process.env.PORT || '8787', 10);
const HOST = process.env.HOST || '127.0.0.1';
const BASE_PATH = (process.env.BASE_PATH === undefined ? '/repairtown/api' : process.env.BASE_PATH).replace(/\/+$/, '');
const DATA_FILE = process.env.DATA_FILE || path.join(__dirname, 'data', 'friends.json');
const RATE_LIMIT = parseInt(process.env.RATE_LIMIT || '60', 10); // istek / dakika / IP
const TRUST_PROXY = process.env.TRUST_PROXY !== '0';

const MAX_BODY = 4096;
const MAX_FRIENDS = 50;
const MAX_BLOCKS = 200;
const MAX_REPORTS_PER_PLAYER = 25;
const BONUS_THRESHOLD = 3;
const GIFT_KEEP_DAYS = 30;
const deletionKeys = new Map();
const CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'; // 0/O/1/I yok

// ---- veri ----
let db = { players: {}, byDevice: {}, byCode: {}, byToken: {}, gifts: {}, sends: {}, daily: {}, funnel: {}, reports: {} };
let dirty = false;
let flushTimer = null;

function load() {
  try {
    const text = fs.readFileSync(DATA_FILE, 'utf8');
    const parsed = JSON.parse(text);
    db = Object.assign(db, parsed);
    deletionKeys.clear();
    let removedLegacyNames = false;
    for (const player of Object.values(db.players)) {
      indexDeletionKey(player);
      if ('name' in player || 'city' in player) {
        delete player.name;
        delete player.city;
        removedLegacyNames = true;
      }
    }
    if (removedLegacyNames) markDirty();
  } catch (error) {
    if (error.code !== 'ENOENT') { console.error('[arkadas] veri dosyası okunamadı: ' + error.message); process.exit(1); }
  }
}

function flush() {
  if (flushTimer) { clearTimeout(flushTimer); flushTimer = null; }
  if (!dirty) return true;
  dirty = false;
  const temp = DATA_FILE + '.tmp';
  try {
    fs.mkdirSync(path.dirname(DATA_FILE), { recursive: true });
    fs.writeFileSync(temp, JSON.stringify(db));
    fs.renameSync(temp, DATA_FILE);
    return true;
  } catch (error) {
    dirty = true;
    console.error('[arkadas] veri yazılamadı: ' + error.message);
    return false;
  }
}

function markDirty() {
  dirty = true;
  if (!flushTimer) flushTimer = setTimeout(flush, 300);
}

// ---- yardımcılar ----
const today = () => new Date().toISOString().slice(0, 10);
const nowIso = () => new Date().toISOString();
const sha256 = (text) => crypto.createHash('sha256').update(text).digest('hex');

function indexDeletionKey(player) {
  deletionKeys.set(sha256('rt-delete:' + player.token), player.id);
}

function deleteAccount(player) {
  if (!player) return;
  const before = JSON.stringify(db);
  const id = player.id;
  for (const other of Object.values(db.players)) {
    other.friends = other.friends.filter(friend => friend !== id);
    if (other.blocked) other.blocked = other.blocked.filter(playerId => playerId !== id);
  }
  for (const [key, report] of Object.entries(db.reports)) {
    if (report.from === id || report.to === id) delete db.reports[key];
  }
  for (const [key, owner] of Object.entries(db.byDevice)) if (owner === id) delete db.byDevice[key];
  for (const [key, owner] of Object.entries(db.byCode)) if (owner === id) delete db.byCode[key];
  for (const [key, owner] of Object.entries(db.byToken)) if (owner === id) delete db.byToken[key];
  for (const [key, gift] of Object.entries(db.gifts)) if (gift.from === id || gift.to === id) delete db.gifts[key];
  for (const key of Object.keys(db.sends)) if (key.split('|').includes(id)) delete db.sends[key];
  delete db.daily[id];
  delete db.players[id];
  dirty = true;
  if (!flush()) {
    db = JSON.parse(before);
    markDirty();
    fail(503, 'delete_unavailable');
  }
  deletionKeys.delete(sha256('rt-delete:' + player.token));
}

function publicName(player) {
  return 'RT-' + player.id.slice(0, 6).toUpperCase();
}

function blockedBetween(a, b) {
  return Boolean((a.blocked || []).includes(b.id) || (b.blocked || []).includes(a.id));
}

function newCode() {
  for (;;) {
    const bytes = crypto.randomBytes(6);
    let code = '';
    for (let i = 0; i < 6; i++) code += CODE_ALPHABET[bytes[i] % CODE_ALPHABET.length];
    if (!db.byCode[code]) return code;
  }
}

function normalizeCode(value) {
  return typeof value === 'string' ? value.toUpperCase().replace(/[^A-Z0-9]/g, '') : '';
}

function authenticate(token) {
  if (typeof token !== 'string' || !/^[0-9a-f]{64}$/.test(token)) return null;
  const hash = sha256(token);
  const id = db.byToken[hash];
  const player = id && db.players[id];
  if (!player) return null;
  const a = Buffer.from(player.token, 'hex');
  const b = Buffer.from(token, 'hex');
  if (a.length !== b.length || !crypto.timingSafeEqual(a, b)) return null;
  player.lastSeen = nowIso();
  markDirty();
  return player;
}

// Gün değişince eski gönderim/sayaç kayıtlarını ve bayat hediyeleri temizler.
let lastPrunedDay = '';
function prune() {
  const day = today();
  if (day === lastPrunedDay) return;
  lastPrunedDay = day;
  for (const key of Object.keys(db.sends)) if (db.sends[key] !== day) delete db.sends[key];
  for (const key of Object.keys(db.daily)) if (db.daily[key].day !== day) delete db.daily[key];
  const cutoff = Date.now() - GIFT_KEEP_DAYS * 86400000;
  for (const id of Object.keys(db.gifts)) if (Date.parse(db.gifts[id].sentUtc) < cutoff) delete db.gifts[id];
  for (const [key, report] of Object.entries(db.reports)) if (Date.parse(report.sentUtc) < cutoff) delete db.reports[key];
  markDirty();
}

function dailyOf(playerId) {
  const day = today();
  let entry = db.daily[playerId];
  if (!entry || entry.day !== day) entry = db.daily[playerId] = { day, count: 0, bonus: false };
  return entry;
}

function pendingFor(playerId) {
  return Object.values(db.gifts).filter((g) => g.to === playerId).sort((a, b) => a.sentUtc.localeCompare(b.sentUtc));
}

function unfriend(a, b) {
  a.friends = a.friends.filter((id) => id !== b.id);
  b.friends = b.friends.filter((id) => id !== a.id);
  delete db.sends[a.id + '|' + b.id];
  delete db.sends[b.id + '|' + a.id];
  for (const id of Object.keys(db.gifts)) {
    const g = db.gifts[id];
    if ((g.from === a.id && g.to === b.id) || (g.from === b.id && g.to === a.id)) delete db.gifts[id];
  }
}

class ApiError extends Error {
  constructor(status, code) { super(code); this.status = status; this.code = code; }
}
const fail = (status, code) => { throw new ApiError(status, code); };

// Keep anonymous first-session snapshots long enough to compute the weekly test funnel.
const FUNNEL_MAX_RUNS = 20000;
const FUNNEL_KEEP_MS = 14 * 24 * 60 * 60 * 1000;

function funnelSummary() {
  const atLeastMinute = Array(11).fill(0);
  const furthestTutorialStep = Array(11).fill(0);
  let firstBench = 0;
  let firstShift = 0;
  const cutoff = Date.now() - FUNNEL_KEEP_MS;
  for (const row of Object.values(db.funnel)) {
    if (row.at < cutoff) continue;
    for (let i = 0; i <= row.minute; i++) atLeastMinute[i]++;
    furthestTutorialStep[row.tutorial]++;
    firstBench += Number(row.firstBench);
    firstShift += Number(row.firstShift);
  }
  return { sessions: atLeastMinute[0], atLeastMinute, furthestTutorialStep, firstBench, firstShift };
}

// ---- uç noktalar ----
const routes = {
  'GET /v1/health': () => ({ ok: true }),

  'POST /v1/funnel': (body) => {
    if (process.env.FUNNEL_ENABLED !== '1') fail(404, 'not_found');
    const { run, minute, tutorial, firstBench, firstShift } = body;
    if (typeof run !== 'string' || !/^[0-9a-f]{32}$/.test(run)
      || !Number.isInteger(minute) || minute < 0 || minute > 10
      || !Number.isInteger(tutorial) || tutorial < 0 || tutorial > 10
      || typeof firstBench !== 'boolean' || typeof firstShift !== 'boolean') fail(400, 'bad_sample');
    const now = Date.now();
    const current = db.funnel[run];
    if (!current) {
      for (const [id, row] of Object.entries(db.funnel)) {
        if (row.at < now - FUNNEL_KEEP_MS) delete db.funnel[id];
      }
      if (Object.keys(db.funnel).length >= FUNNEL_MAX_RUNS) fail(429, 'funnel_full');
    }
    db.funnel[run] = {
      at: current ? current.at : now,
      minute: current ? Math.max(current.minute, minute) : minute,
      tutorial: current ? Math.max(current.tutorial, tutorial) : tutorial,
      firstBench: firstBench || Boolean(current && current.firstBench),
      firstShift: firstShift || Boolean(current && current.firstShift)
    };
    markDirty();
    return { ok: true };
  },

  // Oyunun açılış/çökme raporu: kişisel veri yok; satır başına bir JSON, 2 MB'ta döner.
  'POST /v1/diag': (body) => {
    const pick = (value, max) => (typeof value === 'string' ? value : String(value == null ? '' : value)).replace(/[\u0000-\u0008\u000b-\u001f]/g, ' ').slice(0, max);
    const entry = { at: new Date().toISOString(), build: pick(body.build, 80), device: pick(body.device, 60), os: pick(body.os, 80), memoryMb: Number(body.memoryMb) || 0, step: pick(body.step, 40), error: pick(body.error, 700), tail: pick(body.tail, 2600) };
    const file = path.join(path.dirname(DATA_FILE), 'diag.log');
    try { if (fs.existsSync(file) && fs.statSync(file).size > 2 * 1024 * 1024) fs.renameSync(file, file + '.1'); } catch (_) { }
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.appendFileSync(file, JSON.stringify(entry) + '\n');
    return { ok: true };
  },

  'POST /v1/register': (body) => {
    const deviceId = body.deviceId;
    if (typeof deviceId !== 'string' || deviceId.length < 8 || deviceId.length > 128) fail(400, 'bad_device');
    const deviceHash = sha256('rt-device:' + deviceId);
    let player = db.players[db.byDevice[deviceHash]];
    if (!player) {
      const id = crypto.randomBytes(8).toString('hex');
      const token = crypto.randomBytes(32).toString('hex');
      player = { id, code: newCode(), token, created: nowIso(), lastSeen: nowIso(), friends: [] };
      db.players[id] = player;
      db.byDevice[deviceHash] = id;
      db.byCode[player.code] = id;
      db.byToken[sha256(token)] = id;
      indexDeletionKey(player);
    }
    player.lastSeen = nowIso();
    markDirty();
    return { playerId: player.id, code: player.code, token: player.token, name: publicName(player), city: '' };
  },

  'POST /v1/account/delete': (body, me) => {
    if (body.confirm !== true) fail(400, 'confirmation_required');
    deleteAccount(me);
    return { ok: true };
  },

  'POST /v1/profile': (body, me) => {
    // Compatibility for old clients. User-written profile names are not shared.
    return { ok: true, name: publicName(me), city: '' };
  },

  'POST /v1/friends/add': (body, me) => {
    const code = normalizeCode(body.code);
    if (code.length !== 6) fail(400, 'bad_code');
    const other = db.players[db.byCode[code]];
    if (!other) fail(404, 'code_not_found');
    if (other.id === me.id) fail(400, 'self');
    if (other.socialRestricted || blockedBetween(me, other)) fail(409, 'friend_unavailable');
    if (me.friends.includes(other.id)) fail(409, 'already_friends');
    if (me.friends.length >= MAX_FRIENDS) fail(409, 'friend_limit');
    if (other.friends.length >= MAX_FRIENDS) fail(409, 'their_friend_limit');
    me.friends.push(other.id);
    if (!other.friends.includes(me.id)) other.friends.push(me.id);
    markDirty();
    return { ok: true, playerId: other.id, name: publicName(other), city: '' };
  },

  'POST /v1/friends/remove': (body, me) => {
    const other = db.players[body.playerId];
    if (!other) fail(404, 'not_found');
    unfriend(me, other);
    markDirty();
    return { ok: true };
  },

  'POST /v1/friends/block': (body, me) => {
    const other = db.players[body.playerId];
    if (!other || !me.friends.includes(other.id)) fail(404, 'not_friend');
    const blocked = me.blocked || [];
    if (blocked.length >= MAX_BLOCKS) fail(409, 'block_limit');
    me.blocked = [...blocked, other.id];
    unfriend(me, other);
    markDirty();
    return { ok: true };
  },

  'POST /v1/friends/unblock': (body, me) => {
    me.blocked = (me.blocked || []).filter(id => id !== body.playerId);
    markDirty();
    return { ok: true };
  },

  'POST /v1/friends/report': (body, me) => {
    const other = db.players[body.playerId];
    if (!other || !me.friends.includes(other.id)) fail(404, 'not_friend');
    if (body.reason !== 'unwanted_interaction' && body.reason !== 'other') fail(400, 'bad_reason');
    const key = me.id + '|' + other.id;
    if (!db.reports[key]) {
      if (Object.values(db.reports).filter(row => row.from === me.id).length >= MAX_REPORTS_PER_PLAYER)
        fail(429, 'report_limit');
      db.reports[key] = { from: me.id, to: other.id, reason: body.reason, sentUtc: nowIso(), state: 'pending' };
      markDirty();
    }
    return { ok: true };
  },

  'GET /v1/moderation/reports': () => ({
    reports: Object.entries(db.reports).filter(([, row]) => row.state === 'pending')
      .map(([id, row]) => ({ id, playerId: row.to, reason: row.reason, sentUtc: row.sentUtc })),
  }),

  'POST /v1/moderation/resolve': (body) => {
    const report = db.reports[body.id];
    if (!report || report.state !== 'pending') fail(404, 'not_found');
    if (body.action !== 'dismiss' && body.action !== 'restrict') fail(400, 'bad_action');
    if (body.action === 'restrict') {
      const player = db.players[report.to];
      if (player) {
        player.socialRestricted = true;
        for (const friendId of [...player.friends]) {
          if (db.players[friendId]) unfriend(player, db.players[friendId]);
        }
      }
    }
    report.state = body.action;
    markDirty();
    return { ok: true };
  },

  'POST /v1/conveyor/leaderboard': (body, me) => {
    if (!Number.isInteger(body.score) || body.score < 0 || body.score > 1100) fail(400, 'bad_score');
    const day = new Date();
    day.setUTCHours(0, 0, 0, 0);
    day.setUTCDate(day.getUTCDate() - ((day.getUTCDay() + 6) % 7));
    const week = day.toISOString().slice(0, 10);
    if (body.score > 0 && (me.conveyorWeek !== week || body.score > me.conveyorBest)) {
      me.conveyorWeek = week;
      me.conveyorBest = body.score;
      markDirty();
    }
    const scores = [me.id, ...me.friends]
      .map((id) => db.players[id])
      .filter((p) => p && p.conveyorWeek === week && Number.isInteger(p.conveyorBest) && p.conveyorBest > 0)
      .map((p) => ({ name: publicName(p), score: p.conveyorBest }))
      .sort((a, b) => b.score - a.score || a.name.localeCompare(b.name));
    return { scores };
  },

  'GET /v1/friends': (body, me) => {
    const day = today();
    const friends = me.friends.map((id) => db.players[id]).filter(Boolean).map((p) => ({
      playerId: p.id, name: publicName(p), city: '', lastSeenUtc: p.lastSeen, canGiftToday: db.sends[me.id + '|' + p.id] !== day,
    }));
    friends.sort((a, b) => (b.lastSeenUtc || '').localeCompare(a.lastSeenUtc || ''));
    const daily = dailyOf(me.id);
    const blocked = (me.blocked || []).map(id => db.players[id]).filter(Boolean)
      .map(player => ({ playerId: player.id, name: publicName(player) }));
    return { code: me.code, friends, blocked, sentToday: daily.count, bonusEarnedToday: daily.bonus, bonusThreshold: BONUS_THRESHOLD, pendingGifts: pendingFor(me.id).length };
  },

  'POST /v1/gifts/send': (body, me) => {
    const other = db.players[body.playerId];
    if (!other || !me.friends.includes(other.id)) fail(404, 'not_friend');
    const day = today();
    const key = me.id + '|' + other.id;
    if (db.sends[key] === day) fail(409, 'already_sent');
    db.sends[key] = day;
    const giftId = crypto.randomBytes(8).toString('hex');
    db.gifts[giftId] = { id: giftId, from: me.id, to: other.id, sentUtc: nowIso() };
    const daily = dailyOf(me.id);
    daily.count++;
    let bonusEarned = false;
    if (!daily.bonus && daily.count >= BONUS_THRESHOLD) { daily.bonus = true; bonusEarned = true; }
    markDirty();
    return { ok: true, sentToday: daily.count, bonusEarned, bonusThreshold: BONUS_THRESHOLD };
  },

  'GET /v1/gifts': (body, me) => ({
    gifts: pendingFor(me.id).map((g) => ({ giftId: g.id, fromName: db.players[g.from] ? publicName(db.players[g.from]) : '', sentUtc: g.sentUtc })),
  }),

  // max verilirse en eski max hediye alınır, kalanlar bekler.
  'POST /v1/gifts/claim': (body, me) => {
    let list = pendingFor(me.id);
    const max = parseInt(body.max, 10);
    if (max > 0) list = list.slice(0, max);
    for (const g of list) delete db.gifts[g.id];
    if (list.length) markDirty();
    return { count: list.length, remaining: pendingFor(me.id).length };
  },
};

// ---- hız sınırı ----
const buckets = new Map();
function rateLimited(ip) {
  const minute = Math.floor(Date.now() / 60000);
  let bucket = buckets.get(ip);
  if (!bucket || bucket.minute !== minute) { bucket = { minute, count: 0 }; buckets.set(ip, bucket); }
  bucket.count++;
  return bucket.count > RATE_LIMIT;
}
setInterval(() => {
  const minute = Math.floor(Date.now() / 60000);
  for (const [ip, bucket] of buckets) if (bucket.minute !== minute) buckets.delete(ip);
}, 60000).unref();

function clientIp(req) {
  if (TRUST_PROXY) {
    const real = req.headers['x-real-ip'];
    if (typeof real === 'string' && real) return real.trim();
    const forwarded = req.headers['x-forwarded-for'];
    if (typeof forwarded === 'string' && forwarded) return forwarded.split(',').pop().trim();
  }
  return req.socket.remoteAddress || '?';
}

function send(res, status, payload) {
  const text = JSON.stringify(payload);
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Content-Length': Buffer.byteLength(text), 'Cache-Control': 'no-store' });
  res.end(text);
}

function readBody(req) {
  return new Promise((resolve, reject) => {
    if (parseInt(req.headers['content-length'] || '0', 10) > MAX_BODY) { reject(new ApiError(413, 'too_large')); return; }
    const chunks = [];
    let size = 0;
    req.on('data', (chunk) => {
      size += chunk.length;
      if (size > MAX_BODY) { req.removeAllListeners('data'); req.resume(); reject(new ApiError(413, 'too_large')); return; }
      chunks.push(chunk);
    });
    req.on('end', () => resolve(Buffer.concat(chunks).toString('utf8')));
    req.on('error', reject);
  });
}

function sendDeletionPage(res, status, message) {
  const html = privacy.deletionPage(message);
  res.writeHead(status, {
    'Content-Type': 'text/html; charset=utf-8',
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
    'Referrer-Policy': 'no-referrer',
    'Content-Security-Policy': "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'",
  });
  res.end(html);
}

async function handle(req, res) {
  if (rateLimited(clientIp(req))) return send(res, 429, { error: 'rate_limited' });
  const url = new URL(req.url, 'http://local');
  let route = url.pathname;
  if (BASE_PATH && route.startsWith(BASE_PATH + '/')) route = route.slice(BASE_PATH.length);
  route = route.replace(/\/+$/, '');
  if (req.method === 'GET' && (route === '/privacy' || route === '/community-rules')) {
    const html = route === '/community-rules' ? privacy.communityPage() : privacy.page(process.env.PRIVACY_CONTACT || '');
    res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8', 'Content-Length': Buffer.byteLength(html), 'Cache-Control': 'public, max-age=3600', 'X-Content-Type-Options': 'nosniff' });
    res.end(html);
    return;
  }
  if (route === '/delete-account') {
    if (req.method === 'GET') return sendDeletionPage(res, 200, '');
    if (req.method === 'POST') {
      const form = new URLSearchParams(await readBody(req));
      const key = (form.get('deletionCode') || '').trim().toLowerCase();
      if (!/^[a-f0-9]{64}$/.test(key) || form.get('confirm') !== 'yes')
        return sendDeletionPage(res, 400, 'invalid');
      const player = db.players[deletionKeys.get(key)];
      if (!player) return sendDeletionPage(res, 404, 'missing');
      try {
        deleteAccount(player);
      } catch (error) {
        if (error instanceof ApiError && error.code === 'delete_unavailable') return sendDeletionPage(res, 503, 'retry');
        throw error;
      }
      return sendDeletionPage(res, 200, 'complete');
    }
  }
  const handler = routes[req.method + ' ' + route];
  if (!handler) return send(res, 404, { error: 'not_found' });

  let body = {};
  if (req.method === 'POST') {
    const text = await readBody(req);
    if (text) {
      try { body = JSON.parse(text); } catch (_) { fail(400, 'bad_json'); }
      if (!body || typeof body !== 'object' || Array.isArray(body)) fail(400, 'bad_json');
    }
  }
  prune();
  let me = null;
  if (route.startsWith('/v1/moderation/')) {
    res.setHeader('Referrer-Policy', 'no-referrer');
    const secret = process.env.MODERATION_ADMIN_TOKEN || '';
    if (secret.length < 32) fail(404, 'not_found');
    const supplied = req.headers.authorization || '';
    if (!crypto.timingSafeEqual(Buffer.from(sha256(supplied)), Buffer.from(sha256('Bearer ' + secret))))
      fail(401, 'bad_token');
  } else if (route !== '/v1/register' && route !== '/v1/health' && route !== '/v1/diag' && route !== '/v1/funnel') {
    const header = req.headers.authorization || '';
    const bearer = header.startsWith('Bearer ') ? header.slice(7).trim() : '';
    const token = route === '/v1/account/delete' ? bearer : body.token || url.searchParams.get('token') || bearer;
    me = authenticate(token);
    if (!me) fail(401, 'bad_token');
    if (me.socialRestricted && route !== '/v1/account/delete') fail(403, 'friends_restricted');
  }
  send(res, 200, handler(body, me));
}

function createServer() {
  return http.createServer((req, res) => {
    handle(req, res).catch((error) => {
      if (error instanceof ApiError) {
        if (error.status === 413) res.setHeader('Connection', 'close');
        if (!res.headersSent) send(res, error.status, { error: error.code });
        return;
      }
      console.error('[arkadas] beklenmeyen hata: ' + (error && error.message)); // token içermez
      if (!res.headersSent) send(res, 500, { error: 'server_error' });
    });
  });
}

if (require.main === module) {
  load();
  const server = createServer();
  server.requestTimeout = 10000;
  server.headersTimeout = 10000;
  server.listen(PORT, HOST, () => console.log('[arkadas] ' + HOST + ':' + PORT + BASE_PATH + ' dinleniyor, veri: ' + DATA_FILE));
  const stop = () => { flush(); server.close(() => process.exit(0)); setTimeout(() => process.exit(0), 2000).unref(); };
  process.on('SIGTERM', stop);
  process.on('SIGINT', stop);
}

module.exports = { createServer, load, flush, funnelSummary };
