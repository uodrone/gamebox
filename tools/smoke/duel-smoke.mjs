// Сквозная проверка дуэли на живом сервере: гостевой вход → комната → присоединение → готовность →
// снапшоты → ввод → обрыв одного игрока → победа второго по неявке после grace-периода (или выход).
// Запуск: node tools/smoke/duel-smoke.mjs [http://localhost:5080]
// Требуется Node.js 22+ (встроенный WebSocket). Протокол v2: MessagePack в бинарных кадрах — кодек берётся из клиента игры.
import { MsgPackReader } from '../../games/snowcraft/client/src/net/msgpack-reader.js';
import { MsgPackWriter } from '../../games/snowcraft/client/src/net/msgpack-writer.js';

class Api {
  constructor(base) {
    this.base = base.replace(/\/$/, '');
  }

  async post(path, body, token) {
    const res = await fetch(`${this.base}${path}`, {
      method: 'POST',
      headers: { 'content-type': 'application/json', ...(token ? { authorization: `Bearer ${token}` } : {}) },
      body: JSON.stringify(body ?? {}),
    });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new Error(`${path}: ${res.status} ${JSON.stringify(data)}`);
    return data;
  }
}

class SmokeClient {
  constructor(name, base, ticket, version = 2) {
    this.name = name;
    this.messages = [];
    this.waiters = [];
    const url = `${base.replace(/^http/, 'ws')}/ws?ticket=${encodeURIComponent(ticket)}&v=${version}`;
    this.ws = new WebSocket(url, { headers: { origin: base } });
    this.ws.binaryType = 'arraybuffer';
    this.bytes = { snap: 0, snaps: 0 };
    this.ws.onmessage = (e) => {
      const [t, d] = MsgPackReader.decode(e.data);
      if (t === 'snap') { this.bytes.snap += e.data.byteLength; this.bytes.snaps++; }
      this.onMessage({ t, d });
    };
    this.closed = new Promise((resolve) => { this.ws.onclose = (e) => resolve(e.reason); });
    this.opened = new Promise((resolve, reject) => {
      this.ws.onopen = resolve;
      this.ws.onerror = reject;
    });
  }

  onMessage(msg) {
    this.messages.push(msg);
    this.waiters = this.waiters.filter((w) => {
      if (!w.match(msg)) return true;
      w.resolve(msg);
      return false;
    });
  }

  waitFor(match, ms = 8000) {
    const found = this.messages.find(match);
    if (found) return Promise.resolve(found);
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => reject(new Error(`${this.name}: не дождались сообщения`)), ms);
      this.waiters.push({ match, resolve: (m) => { clearTimeout(timer); resolve(m); } });
    });
  }

  send(t, d) {
    this.ws.send(MsgPackWriter.encode(d === undefined ? [t] : [t, d]));
  }

  count(type) {
    return this.messages.filter((m) => m.t === type).length;
  }
}

class DuelSmoke {
  static async run(base) {
    const api = new Api(base);
    const a = await api.post('/api/v1/guest-sessions', { nick: 'Алиса' });
    const b = await api.post('/api/v1/guest-sessions', {});
    console.log(`гости: ${a.nick}, ${b.nick}`);

    const room = await api.post('/api/v1/rooms', { game: 'snowcraft', mode: 'duel' }, a.token);
    console.log(`комната ${room.code}, место ${room.seat}`);
    const join = await api.post(`/api/v1/rooms/${room.code}/seats`, {}, b.token);
    console.log(`второй игрок: место ${join.seat}`);

    let third = null;
    try { await api.post(`/api/v1/rooms/${room.code}/seats`, {}, (await api.post('/api/v1/guest-sessions', {})).token); } catch (e) { third = e.message; }
    DuelSmoke.check(third && third.includes('room_full'), 'третий игрок получает room_full');

    const outdated = new SmokeClient('старый клиент', base, room.ticket, 1);
    DuelSmoke.check(await outdated.closed === 'protocol_outdated', 'клиент протокола v1 получает protocol_outdated');

    const ca = new SmokeClient('A', base, room.ticket);
    const cb = new SmokeClient('B', base, join.ticket);
    await Promise.all([ca.opened, cb.opened]);
    const welcome = await ca.waitFor((m) => m.t === 'welcome');
    DuelSmoke.check(welcome.d.room === room.code && welcome.d.protocol === 2, 'welcome сообщает комнату и версию протокола');
    const hello = await cb.waitFor((m) => m.t === 'hello');
    DuelSmoke.check(hello.d.side === 'e', 'второе место играет за сторону e');
    await ca.waitFor((m) => m.t === 'lobby' && m.d.players.every((p) => p.connected));

    ca.send('ping', { n: 1.5, rtt: 40 });
    const pong = await ca.waitFor((m) => m.t === 'pong');
    DuelSmoke.check(pong.d.n === 1.5, 'ping/pong с дробным временем');
    ca.send('ready', true);
    cb.send('ready', true);
    await ca.waitFor((m) => m.t === 'countdown');
    await ca.waitFor((m) => m.t === 'start', 6000);
    console.log('матч начался');

    // снапшот: [tick, phase, round, roundTicks, winsP, winsE, winner, player, enemies, balls, obstacles|null, events]
    const first = await ca.waitFor((m) => m.t === 'snap');
    DuelSmoke.check(Array.isArray(first.d[10]) && first.d[10].length > 0, 'первый снапшот ключевой: с препятствиями');
    const second = await ca.waitFor((m) => m.t === 'snap' && m.d[0] > first.d[0]);
    DuelSmoke.check(second.d[10] === null, 'следующие снапшоты без препятствий');
    const boy = first.d[7][0];
    ca.send('in', [0, 0, boy[0], boy[1]]);
    await new Promise((r) => setTimeout(r, 600));
    ca.send('in', [2, 0, 0, 0]);
    await ca.waitFor((m) => m.t === 'snap' && m.d[11].some((e) => e[0] === 'throw'), 3000);
    console.log(`снапшотов за ~1 с: ${ca.count('snap')} (ожидается около 20 в секунду)`);
    DuelSmoke.check(ca.count('snap') >= 10, 'снапшоты идут');
    console.log(`средний размер снапшота: ${Math.round(ca.bytes.snap / ca.bytes.snaps)} байт`);

    // плохой ввод не роняет комнату
    ca.send('in', ['x', 99, 1e9]);
    ca.ws.send(Uint8Array.of(0xc1, 0xff, 0x00));
    ca.ws.send('текстовый кадр игнорируется');

    cb.send('leave');
    const end = await ca.waitFor((m) => m.t === 'end', 5000);
    DuelSmoke.check(end.d.winnerSeat === 0, 'ушедший игрок проигрывает по неявке');
    console.log('итог:', JSON.stringify(end.d));
    ca.ws.close();
    console.log('OK');
  }

  static check(cond, what) {
    if (!cond) throw new Error(`Проверка не прошла: ${what}`);
    console.log(`  ✓ ${what}`);
  }
}

DuelSmoke.run(process.argv[2] || 'http://localhost:5080').catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
