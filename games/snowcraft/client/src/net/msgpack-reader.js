// Чтение MessagePack для протокола GameBox v2: все форматы спецификации, кроме ext (сервер их не шлёт).
// map превращается в обычный объект, bin — в Uint8Array, 64-битные целые — в Number.

export class MsgPackReader {
  static #decoder = new TextDecoder();
  static MAX_DEPTH = 32;

  /** @param {Uint8Array} bytes */
  constructor(bytes) {
    this.bytes = bytes;
    this.view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    this.pos = 0;
  }

  /** @param {Uint8Array | ArrayBuffer} data */
  static decode(data) {
    const r = new MsgPackReader(data instanceof Uint8Array ? data : new Uint8Array(data));
    const value = r.read(0);
    if (r.pos !== r.bytes.length) throw new Error('MessagePack: лишние байты в конце сообщения');
    return value;
  }

  read(depth) {
    if (depth > MsgPackReader.MAX_DEPTH) throw new Error('MessagePack: слишком глубокая вложенность');
    const b = this.u8();
    if (b <= 0x7f) return b;
    if (b >= 0xe0) return b - 0x100;
    if ((b & 0xf0) === 0x80) return this.map(b & 0x0f, depth);
    if ((b & 0xf0) === 0x90) return this.array(b & 0x0f, depth);
    if ((b & 0xe0) === 0xa0) return this.str(b & 0x1f);
    switch (b) {
      case 0xc0: return null;
      case 0xc2: return false;
      case 0xc3: return true;
      case 0xc4: return this.bin(this.u8());
      case 0xc5: return this.bin(this.u16());
      case 0xc6: return this.bin(this.u32());
      case 0xca: return this.take(4, (at) => this.view.getFloat32(at));
      case 0xcb: return this.take(8, (at) => this.view.getFloat64(at));
      case 0xcc: return this.u8();
      case 0xcd: return this.u16();
      case 0xce: return this.u32();
      case 0xcf: return this.take(8, (at) => Number(this.view.getBigUint64(at)));
      case 0xd0: return this.take(1, (at) => this.view.getInt8(at));
      case 0xd1: return this.take(2, (at) => this.view.getInt16(at));
      case 0xd2: return this.take(4, (at) => this.view.getInt32(at));
      case 0xd3: return this.take(8, (at) => Number(this.view.getBigInt64(at)));
      case 0xd9: return this.str(this.u8());
      case 0xda: return this.str(this.u16());
      case 0xdb: return this.str(this.u32());
      case 0xdc: return this.array(this.u16(), depth);
      case 0xdd: return this.array(this.u32(), depth);
      case 0xde: return this.map(this.u16(), depth);
      case 0xdf: return this.map(this.u32(), depth);
      default: throw new Error(`MessagePack: формат 0x${b.toString(16)} не поддерживается`);
    }
  }

  array(n, depth) {
    this.need(n); // каждый элемент — хотя бы байт: защита от заголовка с огромной длиной
    const out = new Array(n);
    for (let i = 0; i < n; i++) out[i] = this.read(depth + 1);
    return out;
  }

  map(n, depth) {
    this.need(n * 2);
    const out = {};
    for (let i = 0; i < n; i++) {
      const key = this.read(depth + 1);
      if (typeof key !== 'string') throw new Error('MessagePack: ключ map не строка');
      // ключи вида __proto__ не должны менять прототип объекта
      Object.defineProperty(out, key, { value: this.read(depth + 1), enumerable: true, writable: true, configurable: true });
    }
    return out;
  }

  str(n) {
    return this.take(n, (at) => MsgPackReader.#decoder.decode(this.bytes.subarray(at, at + n)));
  }

  bin(n) {
    return this.take(n, (at) => this.bytes.slice(at, at + n));
  }

  u8() { return this.take(1, (at) => this.view.getUint8(at)); }

  u16() { return this.take(2, (at) => this.view.getUint16(at)); }

  u32() { return this.take(4, (at) => this.view.getUint32(at)); }

  take(size, fn) {
    this.need(size);
    const value = fn(this.pos);
    this.pos += size;
    return value;
  }

  need(size) {
    if (this.pos + size > this.bytes.length) throw new Error('MessagePack: сообщение оборвано');
  }
}
