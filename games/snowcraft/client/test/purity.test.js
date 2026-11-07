import { describe, it, expect } from 'vitest';
import { readdirSync, readFileSync } from 'node:fs';

// Требование ТЗ: игра ничего не сохраняет и не делает сетевых запросов.
const FORBIDDEN = [
  /localStorage/, /sessionStorage/, /indexedDB/, /document\.cookie/,
  /\bfetch\s*\(/, /XMLHttpRequest/, /WebSocket/, /sendBeacon/, /serviceWorker/, /caches\./,
];

describe('исходники', () => {
  const files = readdirSync(new URL('../src/', import.meta.url)).filter((f) => f.endsWith('.js'));
  it('нашлись исходники', () => expect(files.length).toBeGreaterThan(5));
  for (const f of files) {
    it(`${f}: без хранилищ браузера и сети`, () => {
      const text = readFileSync(new URL(`../src/${f}`, import.meta.url), 'utf8');
      for (const re of FORBIDDEN) expect(text).not.toMatch(re);
    });
  }
});
