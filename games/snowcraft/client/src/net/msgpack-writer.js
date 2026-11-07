// Запись MessagePack для протокола GameBox v2. Целые числа — в самом коротком виде (как пишет сервер на C#),
// дробные — float64, строки — UTF-8, объекты — map в порядке полей. Байты совпадают с серверными
// (проверяется общими векторами shared/test-vectors/protocol/messages.json).

export class MsgPackWriter {
  static #encoder = new TextEncoder();

  constructor(capacity = 256) {
    this.bytes = new Uint8Array(capacity);
    this.view = new DataView(this.bytes.buffer);
    this.length = 0;
  }

  /** @returns {Uint8Array} */
  static encode(value) {
    const w = new MsgPackWriter();
    w.write(value, 0);
    return w.bytes.slice(0, w.length);
  }

  write(value, depth) {
    if (depth > 32) throw new Error('MessagePack: слишком глубокая вложенность');
    if (value === null || value === undefined) this.byte(0xc0);
    else if (value === false) this.byte(0xc2);
    else if (value === true) this.byte(0xc3);
    else if (typeof value === 'number') this.number(value);
    else if (typeof value === 'string') this.string(value);
    else if (Array.isArray(value)) {
      this.header(value.length, 0x90, 0xdc, 0xdd);
      for (const item of value) this.write(item, depth + 1);
    } else if (typeof value === 'object') {
      const keys = Object.keys(value).filter((k) => value[k] !== undefined);
      this.header(keys.length, 0x80, 0xde, 0xdf);
      for (const k of keys) {
        this.string(k);
        this.write(value[k], depth + 1);
      }
    } else {
      throw new Error(`MessagePack: тип ${typeof value} не поддерживается`);
    }
  }

  number(n) {
    if (!Number.isSafeInteger(n)) {
      this.ensure(9);
      this.bytes[this.length] = 0xcb;
      this.view.setFloat64(this.length + 1, n);
      this.length += 9;
    } else if (n >= 0) {
      if (n <= 0x7f) this.byte(n);
      else if (n <= 0xff) this.fixed(0xcc, 1, n);
      else if (n <= 0xffff) this.fixed(0xcd, 2, n);
      else if (n <= 0xffffffff) this.fixed(0xce, 4, n);
      else this.fixed(0xcf, 8, n);
    } else if (n >= -32) this.byte(0xe0 | (n + 32));
    else if (n >= -0x80) this.fixed(0xd0, -1, n);
    else if (n >= -0x8000) this.fixed(0xd1, -2, n);
    else if (n >= -0x80000000) this.fixed(0xd2, -4, n);
    else this.fixed(0xd3, -8, n);
  }

  string(s) {
    const utf8 = MsgPackWriter.#encoder.encode(s);
    const n = utf8.length;
    if (n <= 31) this.byte(0xa0 | n);
    else if (n <= 0xff) this.fixed(0xd9, 1, n);
    else if (n <= 0xffff) this.fixed(0xda, 2, n);
    else this.fixed(0xdb, 4, n);
    this.ensure(n);
    this.bytes.set(utf8, this.length);
    this.length += n;
  }

  /** Заголовок массива или map: fix-форма до 15 элементов, затем 16- и 32-битная длина. */
  header(n, fix, mark16, mark32) {
    if (n <= 15) this.byte(fix | n);
    else if (n <= 0xffff) this.fixed(mark16, 2, n);
    else this.fixed(mark32, 4, n);
  }

  /** Маркер и целое заданной ширины; отрицательная ширина — знаковое. */
  fixed(mark, width, n) {
    const size = Math.abs(width);
    this.ensure(1 + size);
    this.bytes[this.length] = mark;
    const at = this.length + 1;
    switch (width) {
      case 1: this.view.setUint8(at, n); break;
      case 2: this.view.setUint16(at, n); break;
      case 4: this.view.setUint32(at, n); break;
      case 8: this.view.setBigUint64(at, BigInt(n)); break;
      case -1: this.view.setInt8(at, n); break;
      case -2: this.view.setInt16(at, n); break;
      case -4: this.view.setInt32(at, n); break;
      default: this.view.setBigInt64(at, BigInt(n)); break;
    }
    this.length += 1 + size;
  }

  byte(b) {
    this.ensure(1);
    this.bytes[this.length++] = b;
  }

  ensure(extra) {
    if (this.length + extra <= this.bytes.length) return;
    let size = this.bytes.length * 2;
    while (size < this.length + extra) size *= 2;
    const next = new Uint8Array(size);
    next.set(this.bytes.subarray(0, this.length));
    this.bytes = next;
    this.view = new DataView(next.buffer);
  }
}
