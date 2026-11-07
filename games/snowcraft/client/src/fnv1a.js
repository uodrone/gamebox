// Хеш FNV-1a над 32-битными целыми: контрольная сумма состояния симуляции.

/** FNV-1a над 32-битными целыми (порт на C#: SnowCraftSim.StateHash). */
export class Fnv1a {
  constructor() {
    this.h = 0x811c9dc5;
    this.mix = this.mix.bind(this);
  }

  mix(v) {
    this.h ^= v | 0;
    this.h = Math.imul(this.h, 0x01000193) >>> 0;
  }

  get value() {
    return this.h >>> 0;
  }
}
