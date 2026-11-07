// Сквозная проверка дуэли на живом сервере: гостевой вход → комната → присоединение → готовность →
// снапшоты → ввод → обрыв одного игрока → победа второго по неявке после grace-периода (или выход).
// Запуск: node tools/smoke/duel-smoke.mjs [http://localhost:5080]
// Требуется Node.js 22+ (встроенный WebSocket).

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
  constructor(name, base, ticket) {
    this.name = name;
    this.messages = [];
    this.waiters = [];
    const url = `${base.replace(/^http/, 'ws')}/ws?ticket=${encodeURIComponent(ticket)}`;
    this.ws = new WebSocket(url, { headers: { origin: base } });
    this.bytes = { snap: 0, snaps: 0 };
    this.ws.onmessage = (e) => {
      const msg = JSON.parse(e.data);
      if (msg.t === 'snap') { this.bytes.snap += e.data.length; this.bytes.snaps++; }
      this.onMessage(msg);
    };
    this.closed = new Promise((resolve) => { this.ws.onclose = (e) => resolve(e.code); });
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
    this.ws.send(JSON.stringify({ t, d }));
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

    const ca = new SmokeClient('A', base, room.ticket);
    const cb = new SmokeClient('B', base, join.ticket);
    await Promise.all([ca.opened, cb.opened]);
    const hello = await cb.waitFor((m) => m.t === 'hello');
    DuelSmoke.check(hello.d.side === 'e', 'второе место играет за сторону e');
    await ca.waitFor((m) => m.t === 'lobby' && m.d.players.every((p) => p.connected));

    ca.send('ping', { n: 1 });
    await ca.waitFor((m) => m.t === 'pong');
    ca.send('ready', true);
    cb.send('ready', true);
    await ca.waitFor((m) => m.t === 'countdown');
    await ca.waitFor((m) => m.t === 'start', 6000);
    console.log('матч начался');

    const first = await ca.waitFor((m) => m.t === 'snap');
    const boy = first.d.p[0];
    ca.send('in', [0, 0, boy[0], boy[1]]);
    await new Promise((r) => setTimeout(r, 600));
    ca.send('in', [2, 0, 0, 0]);
    await ca.waitFor((m) => m.t === 'snap' && m.d.ev.some((e) => e[0] === 'throw'), 3000);
    console.log(`снапшотов за ~1 с: ${ca.count('snap')} (ожидается около 20 в секунду)`);
    DuelSmoke.check(ca.count('snap') >= 10, 'снапшоты идут');
    console.log(`средний размер снапшота: ${Math.round(ca.bytes.snap / ca.bytes.snaps)} байт`);

    // плохой ввод не роняет комнату
    ca.send('in', ['x', 99, 1e9]);
    ca.ws.send('{not json');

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
