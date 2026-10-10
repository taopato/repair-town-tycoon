// Runs a focused browser smoke test against the offline preview.
// Requires Node.js 22+ and installed Chrome; uses the built-in WebSocket client.
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { pathToFileURL } = require('node:url');

const root = path.resolve(__dirname, '..');
const chrome = String.raw`C:\Program Files\Google\Chrome\Application\chrome.exe`;
const profile = path.join(root, 'Artifacts', `ChromeSmokeProfile-${process.pid}-${Date.now()}`);
const portFile = path.join(profile, 'DevToolsActivePort');
fs.mkdirSync(profile, { recursive: true });
const pageUrl = pathToFileURL(path.join(root, 'preview', 'index.html')).href;
const browser = spawn(chrome, [
  '--headless=new', '--no-first-run', '--no-default-browser-check',
  '--remote-debugging-port=0', `--user-data-dir=${profile}`, pageUrl
], { stdio: 'ignore', windowsHide: true });
const pause = ms => new Promise(resolve => setTimeout(resolve, ms));

async function run() {
  for (let i = 0; i < 60 && !fs.existsSync(portFile); i++) await pause(100);
  if (!fs.existsSync(portFile)) throw new Error('Chrome DevTools port not available');
  const port = fs.readFileSync(portFile, 'utf8').split('\n')[0].trim();
  const targets = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
  const target = targets.find(x => x.type === 'page' && x.url.startsWith('file:'));
  if (!target) throw new Error('Preview tab not found');
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.addEventListener('open', resolve, { once: true }); ws.addEventListener('error', reject, { once: true }); });
  let nextId = 1;
  const pending = new Map();
  ws.addEventListener('message', event => {
    const msg = JSON.parse(event.data);
    if (!msg.id || !pending.has(msg.id)) return;
    const [resolve, reject] = pending.get(msg.id);
    pending.delete(msg.id);
    if (msg.error) reject(new Error(msg.error.message)); else resolve(msg.result);
  });
  function send(method, params = {}) {
    const id = nextId++;
    return new Promise((resolve, reject) => { pending.set(id, [resolve, reject]); ws.send(JSON.stringify({ id, method, params })); });
  }
  async function evalJs(expression) {
    const result = await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.text);
    return result.result.value;
  }
  try {
    for (let i = 0; i < 30 && await evalJs('document.readyState') !== 'complete'; i++) await pause(100);
    const initial = await evalJs('document.querySelector("#coins").textContent');
    if (initial !== '80') throw new Error(`Expected 80 initial coins, got ${initial}`);
    await evalJs('document.querySelector("#addStation").click()');
    const afterBuy = await evalJs('document.querySelector("#coins").textContent + "/" + document.querySelector("#stationCount").textContent');
    if (afterBuy !== '20/2/3') throw new Error(`Purchase did not update state: ${afterBuy}`);
    await evalJs('document.querySelector("#lang").click()');
    const title = await evalJs('document.querySelector("#title").textContent');
    if (title !== 'Repair Town') throw new Error(`Language switch failed: ${title}`);
    await send('Page.reload', { ignoreCache: true });
    await pause(700);
    const restored = await evalJs('document.querySelector("#coins").textContent + "/" + document.querySelector("#stationCount").textContent + "/" + document.querySelector("#title").textContent');
    if (restored !== '20/2/3/Repair Town') throw new Error(`Local save failed: ${restored}`);
    await pause(25000);
    const earned = Number(await evalJs('document.querySelector("#coins").textContent'));
    if (earned <= 20) throw new Error(`Customers did not generate repair income: ${earned}`);
    console.log('PASS preview: purchase, TR/EN, reload persistence, automatic repair income');
  } finally {
    try { await send('Browser.close'); } catch { /* browser already closed */ }
    ws.close();
  }
}

run().catch(error => { console.error('FAIL preview:', error.message); browser.kill(); process.exitCode = 1; });
