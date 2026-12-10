// WebSocket-клиент комнаты: протокол v2 (MessagePack в бинарных кадрах), heartbeat (ping/pong)
// и автоматическое переподключение по билету в течение grace-периода (FR-5). Сообщения раздаются обработчикам по типу.
import { MsgPackReader } from './msgpack-reader.js';
import { MsgPackWriter } from './msgpack-writer.js';

export class NetClient {
  static PING_MS = 5000;
  static RETRY_MS = [500, 1000, 2000, 3000, 5000];

  /**
   * @param {string} url адрес /ws?ticket=…
   * @param {{ graceMs?: number, WebSocketImpl?: typeof WebSocket }} [options]
   */
  constructor(url, options = {}) {
    this.url = url;
    this.graceMs = options.graceMs || 30_000;
    this.WebSocketImpl = options.WebSocketImpl || globalThis.WebSocket;
    this.handlers = new Map();
    this.ws = null;
    this.closedByUs = false;
    this.finished = false;
    this.lostAt = 0;
    this.attempt = 0;
    this.rtt = 0;
    this.pingTimer = 0;
    this.retryTimer = 0;
  }

  /** Подписка на тип сообщения ('welcome', 'snap', …) или служебное событие ('open', 'lost', 'gone'). */
  on(type, fn) {
    if (!this.handlers.has(type)) this.handlers.set(type, []);
    this.handlers.get(type).push(fn);
    return this;
  }

  emit(type, data) {
    for (const fn of this.handlers.get(type) || []) {
      try { fn(data); } catch (err) { console.error('SnowCraft net handler', type, err); }
    }
  }

  connect() {
    this.closedByUs = false;
    const ws = new this.WebSocketImpl(this.url);
    ws.binaryType = 'arraybuffer';
    this.ws = ws;
    ws.onopen = () => {
      this.attempt = 0;
      this.lostAt = 0;
      this.startPing();
      this.emit('open');
    };
    ws.onmessage = (e) => this.onMessage(e.data);
    ws.onclose = (e) => this.onClose(e);
    ws.onerror = () => { /* за ним всегда следует close */ };
  }

  /** Сообщение сервера: MessagePack-массив [тип, данные]; текстовые кадры протокол v2 не использует. */
  onMessage(raw) {
    if (!(raw instanceof ArrayBuffer)) return;
    let msg;
    try { msg = MsgPackReader.decode(raw); } catch (err) { return; }
    if (!Array.isArray(msg) || typeof msg[0] !== 'string') return;
    const [t, d] = msg;
    if (t === 'pong' && d && typeof d.n === 'number') this.rtt = Math.round(performance.now() - d.n);
    if (t === 'end' || t === 'bye') this.finished = true;
    this.emit(t, d);
  }

  onClose(e) {
    this.stopPing();
    if (this.closedByUs || this.finished) {
      this.emit('gone', { code: e.reason || 'closed' });
      return;
    }
    // 4xx-подобные причины закрытия от сервера не лечатся переподключением
    if (['replaced', 'room_closed', 'owner_left', 'rate_limited', 'message_too_big', 'protocol_outdated'].includes(e.reason)) {
      this.finished = true;
      this.emit('gone', { code: e.reason });
      return;
    }
    if (!this.lostAt) this.lostAt = performance.now();
    const elapsed = performance.now() - this.lostAt;
    if (elapsed > this.graceMs) {
      this.emit('gone', { code: 'network' });
      return;
    }
    this.emit('lost', { elapsed, graceMs: this.graceMs });
    const delay = NetClient.RETRY_MS[Math.min(this.attempt++, NetClient.RETRY_MS.length - 1)];
    this.retryTimer = setTimeout(() => this.connect(), delay);
  }

  send(t, d) {
    if (this.ws && this.ws.readyState === 1) this.ws.send(MsgPackWriter.encode(d === undefined ? [t] : [t, d]));
  }

  startPing() {
    this.stopPing();
    this.ping();
    this.pingTimer = setInterval(() => this.ping(), NetClient.PING_MS);
  }

  /** Heartbeat; последний измеренный RTT уходит серверу для метрик задержки. */
  ping() {
    this.send('ping', this.rtt > 0 ? { n: performance.now(), rtt: this.rtt } : { n: performance.now() });
  }

  stopPing() {
    clearInterval(this.pingTimer);
    this.pingTimer = 0;
  }

  /** Выйти из комнаты (сервер засчитает уход) и закрыть соединение. */
  leave() {
    this.send('leave');
    this.close();
  }

  close() {
    this.closedByUs = true;
    clearTimeout(this.retryTimer);
    this.stopPing();
    if (this.ws && this.ws.readyState <= 1) this.ws.close(1000, 'bye');
  }
}
