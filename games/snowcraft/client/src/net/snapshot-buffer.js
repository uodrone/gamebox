// Буфер снапшотов с интерполяцией: картинка отстаёт от сервера примерно на 100 мс (ТЗ 9),
// зато движение плавное при снапшотах 20 раз в секунду.

export class SnapshotBuffer {
  static DELAY_TICKS = 6; // 100 мс при 60 тиках в секунду
  static MAX = 32;

  constructor(ticksPerSec = 60) {
    this.ticksPerSec = ticksPerSec;
    this.items = [];
    this.latestAt = 0;
  }

  clear() {
    this.items = [];
  }

  /** @param {ReturnType<import('./snapshot-decoder.js').SnapshotDecoder['decode']>} snap */
  push(snap, now) {
    const last = this.items[this.items.length - 1];
    if (last && snap.tick <= last.tick) {
      if (snap.tick < last.tick - 120) this.items = []; // новый матч или перезапуск сервера
      else return;
    }
    this.items.push(snap);
    if (this.items.length > SnapshotBuffer.MAX) this.items.shift();
    this.latestAt = now;
  }

  get latest() {
    return this.items[this.items.length - 1] || null;
  }

  /** Тик, который сейчас нужно показывать. */
  renderTick(now) {
    const last = this.latest;
    if (!last) return 0;
    const ahead = ((now - this.latestAt) * this.ticksPerSec) / 1000;
    return Math.min(last.tick, last.tick - SnapshotBuffer.DELAY_TICKS + ahead);
  }

  /** Состояние на момент renderTick: позиции интерполированы между соседними снапшотами. */
  sample(now) {
    const items = this.items;
    if (!items.length) return null;
    const t = this.renderTick(now);
    let b = items.findIndex((s) => s.tick >= t);
    if (b < 0) return items[items.length - 1];
    if (b === 0) return items[0];
    const A = items[b - 1];
    const B = items[b];
    if (A.round !== B.round || B.tick === A.tick) return B;
    const k = (t - A.tick) / (B.tick - A.tick);
    const prevBalls = new Map(A.balls.map((x) => [x.id, x]));
    return {
      ...B,
      player: SnapshotBuffer.lerpBoys(A.player, B.player, k),
      enemies: SnapshotBuffer.lerpBoys(A.enemies, B.enemies, k),
      balls: B.balls.map((bb) => {
        const aa = prevBalls.get(bb.id);
        return aa ? SnapshotBuffer.lerpPoint(aa, bb, k) : bb;
      }),
    };
  }

  /** Объект b с координатами, сдвинутыми от a к b на долю k. */
  static lerpPoint(a, b, k) {
    return { ...b, x: a.x + (b.x - a.x) * k, y: a.y + (b.y - a.y) * k };
  }

  /** Мальчики из b, интерполированные от позиций a (по индексу). */
  static lerpBoys(as, bs, k) {
    return bs.map((bb, i) => (as[i] ? SnapshotBuffer.lerpPoint(as[i], bb, k) : bb));
  }

  /** Забрать события снапшотов, чей тик уже показан. */
  takeEvents(now) {
    const t = this.renderTick(now);
    const out = [];
    for (const s of this.items) {
      if (s.tick <= t && s.events.length) {
        out.push(...s.events);
        s.events = [];
      }
    }
    return out;
  }
}
