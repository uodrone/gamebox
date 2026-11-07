// Новогодний «сезон» по дате устройства игрока.
//  'before' — до Нового года осталось не больше месяца (весь декабрь): «С наступающим Новым годом!»
//  'after'  — Новый год уже наступил, прошло меньше 15 дней (1–15 января): «С Новым годом!»
//  null     — остальное время: без новогодних слов.

export class NewYearSeason {
  static DAY = 86400000;
  static DAYS_BEFORE = 31;
  static DAYS_AFTER = 15;

  static mood(now = new Date()) {
    const y = now.getFullYear();
    const thisNY = new Date(y, 0, 1);
    const nextNY = new Date(y + 1, 0, 1);
    const since = (now - thisNY) / NewYearSeason.DAY;
    if (since >= 0 && since < NewYearSeason.DAYS_AFTER) return 'after';
    const until = (nextNY - now) / NewYearSeason.DAY;
    if (until > 0 && until <= NewYearSeason.DAYS_BEFORE) return 'before';
    return null;
  }

  /** Разбор даты для настройки `date`: «ГГГГ-ММ-ДД» понимается как локальный день, иначе обычный Date. */
  static parseDate(value) {
    if (value instanceof Date) return value;
    if (typeof value === 'string') {
      const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
      if (m) return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 12);
      const d = new Date(value);
      if (!Number.isNaN(d.getTime())) return d;
    }
    return new Date();
  }
}
