// Детерминированный генератор (mulberry32) на целочисленной арифметике.
// Одинаковый seed даёт одинаковую последовательность на любой платформе (порт на C#: Rng.cs).

export class Rng {
  /** @param {number} seed */
  constructor(seed) {
    this.s = seed >>> 0;
  }

  /** Следующее 32-битное беззнаковое число. */
  next32() {
    this.s = (this.s + 0x6d2b79f5) >>> 0;
    let t = this.s;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return (t ^ (t >>> 14)) >>> 0;
  }

  /** Целое число в диапазоне [a, b] включительно. */
  int(a, b) {
    return a + (this.next32() % (b - a + 1));
  }
}
