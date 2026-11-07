// Генерация общих тестовых векторов для порта симуляции на C# (ТЗ платформы, раздел 17.4).
// Запуск: npm run vectors → shared/test-vectors/snowcraft/vectors.json
import { writeFileSync, mkdirSync } from 'node:fs';
import { VectorRecorder } from './vector-bot.mjs';

class VectorFile {
  static CASES = [
    { name: 'solo-seed1', mode: 'solo', seed: 1, botSeed: 11, ticks: 3600 },
    { name: 'solo-seed42', mode: 'solo', seed: 42, botSeed: 7, ticks: 6000 },
    { name: 'solo-seed-big', mode: 'solo', seed: 4000000000, botSeed: 99, ticks: 9000 },
    { name: 'solo-seed123', mode: 'solo', seed: 123, botSeed: 5, ticks: 2400 },
    { name: 'solo-finished-lost', mode: 'solo', seed: 2, botSeed: 14, ticks: 30000, every: 600 },
    { name: 'solo-passive-long', mode: 'solo', seed: 2024, botSeed: 0, ticks: 30000, every: 600, passive: true },
    { name: 'duel-seed5', mode: 'duel', seed: 5, botSeed: 3, ticks: 7200 },
    { name: 'duel-seed77', mode: 'duel', seed: 77, botSeed: 21, ticks: 30000 },
  ];

  static write(path) {
    const vectors = VectorFile.CASES.map((c) => VectorRecorder.record(c));
    mkdirSync(new URL('.', path), { recursive: true });
    writeFileSync(path, `${JSON.stringify({ version: 2, generator: 'snowcraft-client sim.js', vectors })}\n`);
    for (const v of vectors) {
      console.log(`${v.name.padEnd(16)} ticks=${v.final.tick} inputs=${v.log.length} phase=${v.final.phase} score=${v.final.score} hash=${v.final.hash}`);
    }
  }
}

VectorFile.write(new URL('../../../../shared/test-vectors/snowcraft/vectors.json', import.meta.url));
