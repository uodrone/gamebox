import { describe, it, expect } from 'vitest';
import { NewYearSeason } from '../src/season.js';
import { GameText } from '../src/strings.js';

class LocalDate {
  static at(y, m, d, h = 12, mi = 0) {
    return new Date(y, m - 1, d, h, mi);
  }
}

describe('новогодний сезон', () => {
  it('до Нового года не больше месяца (весь декабрь): «наступающий»', () => {
    expect(NewYearSeason.mood(LocalDate.at(2026, 12, 1, 0, 0))).toBe('before');
    expect(NewYearSeason.mood(LocalDate.at(2026, 12, 20))).toBe('before');
    expect(NewYearSeason.mood(LocalDate.at(2026, 12, 31, 23, 59))).toBe('before');
  });
  it('первые 15 дней января: «С Новым годом!»', () => {
    expect(NewYearSeason.mood(LocalDate.at(2027, 1, 1, 0, 0))).toBe('after');
    expect(NewYearSeason.mood(LocalDate.at(2027, 1, 8))).toBe('after');
    expect(NewYearSeason.mood(LocalDate.at(2027, 1, 15, 23, 59))).toBe('after');
  });
  it('остальное время сезона нет', () => {
    expect(NewYearSeason.mood(LocalDate.at(2026, 11, 7))).toBe(null);
    expect(NewYearSeason.mood(LocalDate.at(2026, 11, 30, 23, 59))).toBe(null);
    expect(NewYearSeason.mood(LocalDate.at(2027, 1, 16, 0, 0))).toBe(null);
    expect(NewYearSeason.mood(LocalDate.at(2027, 6, 1))).toBe(null);
  });
  it('parseDate понимает ГГГГ-ММ-ДД как локальный день', () => {
    const d = NewYearSeason.parseDate('2026-12-20');
    expect([d.getFullYear(), d.getMonth(), d.getDate()]).toEqual([2026, 11, 20]);
  });
});

describe('тексты конца игры', () => {
  const all = (c) => JSON.stringify(c);
  it('поражение: слова «Поражение» нет, заголовок «Реванш уже ждёт!»', () => {
    for (const mood of ['before', 'after', null]) {
      const c = GameText.endContent({ won: false, mood, round: 3, score: 40 });
      expect(c.title).toBe('Реванш уже ждёт!');
      expect(all(c)).not.toContain('Поражение');
    }
  });
  it('поражение в декабре и январе: приветствие, затем реванш и пожелание удачи', () => {
    const a = GameText.endContent({ won: false, mood: 'before', round: 3, score: 40 });
    expect(a.greeting).toBe('С наступающим Новым годом!');
    expect(a.greetingFirst).toBe(true);
    expect(a.lines[0]).toBe(GameText.wishLostNewYear);
    const b = GameText.endContent({ won: false, mood: 'after', round: 3, score: 40 });
    expect(b.greeting).toBe('С Новым годом!');
  });
  it('поражение вне сезона: без новогодних слов', () => {
    const c = GameText.endContent({ won: false, mood: null, round: 5, score: 80 });
    expect(c.greeting).toBe('');
    expect(all(c)).not.toMatch(/Нов(ым|ого) год/);
    expect(c.stats[0]).toContain('5');
  });
  it('победа в сезон: «Победа!», приветствие и новогоднее пожелание', () => {
    const c = GameText.endContent({ won: true, mood: 'after', round: 20, score: 900 });
    expect(c.title).toBe('Победа!');
    expect(c.greeting).toBe('С Новым годом!');
    expect(c.lines[0]).toBe(GameText.wishWonNewYear);
  });
  it('победа вне сезона: поздравление чемпиону и мотивационная речь', () => {
    const c = GameText.endContent({ won: true, mood: null, round: 20, score: 900 });
    expect(c.greeting).toBe(GameText.cheer);
    expect(c.lines[0]).toBe(GameText.speech);
    expect(all(c)).not.toMatch(/Нов(ым|ого) год/);
  });
  it('стартовый экран: приветствие только в сезон', () => {
    expect(GameText.startContent('before').greeting).toBe('С наступающим Новым годом!');
    expect(GameText.startContent('after').greeting).toBe('С Новым годом!');
    expect(GameText.startContent(null).greeting).toBe('');
    expect(GameText.seasonGreeting(null)).toBe('');
  });
});
