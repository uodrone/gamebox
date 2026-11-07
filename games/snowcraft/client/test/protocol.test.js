// Протокол v2: клиентский MessagePack совпадает с серверным байт в байт (общие векторы) и снапшот дуэли разбирается.
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { MsgPackReader } from '../src/net/msgpack-reader.js';
import { MsgPackWriter } from '../src/net/msgpack-writer.js';
import { SnapshotDecoder } from '../src/net/snapshot-decoder.js';

class Hex {
  static toBytes(hex) {
    return Uint8Array.from(hex.match(/../g).map((h) => parseInt(h, 16)));
  }

  static fromBytes(bytes) {
    return Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('');
  }
}

const vectors = JSON.parse(readFileSync(new URL('../../../../shared/test-vectors/protocol/messages.json', import.meta.url), 'utf8'));

describe('общие векторы протокола v2', () => {
  it('файл векторов записан сервером', () => {
    expect(vectors.version).toBe(2);
    expect(vectors.messages.every((m) => typeof m.hex === 'string')).toBe(true);
  });

  for (const m of vectors.messages) {
    it(`декодирует ${m.name}`, () => {
      expect(MsgPackReader.decode(Hex.toBytes(m.hex))).toEqual(m.value);
    });

    it(`кодирует ${m.name} так же, как сервер`, () => {
      expect(Hex.fromBytes(MsgPackWriter.encode(m.value))).toBe(m.hex);
    });
  }
});

describe('MessagePack: граничные случаи', () => {
  it('большие коллекции и строки переживают круг кодирования', () => {
    const value = { list: Array.from({ length: 70000 }, (_, i) => i - 35000), text: 'ё'.repeat(40000), nested: { a: [1.25, null, true] } };
    expect(MsgPackReader.decode(MsgPackWriter.encode(value))).toEqual(value);
  });

  it('обрыв, лишние байты и чрезмерная вложенность — ошибки, а не мусор', () => {
    expect(() => MsgPackReader.decode(Uint8Array.of(0x92, 0x01))).toThrow();
    expect(() => MsgPackReader.decode(Uint8Array.of(0x01, 0x02))).toThrow();
    expect(() => MsgPackReader.decode(Uint8Array.of(0xdd, 0xff, 0xff, 0xff, 0xff))).toThrow();
    let deep = 1;
    for (let i = 0; i < 40; i++) deep = [deep];
    expect(() => MsgPackReader.decode(MsgPackWriter.encode(deep))).toThrow();
  });

  it('ключ __proto__ не меняет прототип', () => {
    const bytes = Uint8Array.of(0x81, 0xa9, ...new TextEncoder().encode('__proto__'), 0x81, 0xa1, 0x78, 0x01);
    const obj = MsgPackReader.decode(bytes);
    expect(Object.getPrototypeOf(obj)).toBe(Object.prototype);
    expect(obj.x).toBeUndefined();
  });
});

describe('SnapshotDecoder', () => {
  const keyframe = vectors.messages.find((m) => m.name === 'snap-keyframe').value[1];
  const delta = vectors.messages.find((m) => m.name === 'snap-delta').value[1];

  it('разбирает ключевой снапшот', () => {
    const s = new SnapshotDecoder().decode(keyframe);
    expect(s.tick).toBe(1203);
    expect(s.phase).toBe('playing');
    expect(s.wins).toEqual({ p: 1, e: 0 });
    expect(s.winner).toBeNull();
    expect(s.player).toHaveLength(3);
    expect(s.player[1]).toMatchObject({ x: 1010, y: 540, state: 'charging', hits: 1, power: 37 });
    expect(s.balls[1]).toMatchObject({ id: 18, owner: 'e' });
    expect(s.obstacles.map((o) => o.kind)).toEqual(['fort', 'bigTree', 'tree']);
    expect(s.events[0]).toMatchObject({ type: 'throw', owner: 'p', power: 64, tick: 1203 });
    expect(s.events[1]).toMatchObject({ type: 'blocked', kind: 'tree' });
  });

  it('между ключевыми снапшотами держит последние препятствия', () => {
    const decoder = new SnapshotDecoder();
    const first = decoder.decode(keyframe);
    const next = decoder.decode(delta);
    expect(next.tick).toBe(1206);
    expect(next.obstacles).toBe(first.obstacles);
    expect(next.enemies).toEqual([]);
  });

  it('неверная форма снапшота отклоняется', () => {
    expect(() => new SnapshotDecoder().decode({ tick: 1 })).toThrow();
  });
});
