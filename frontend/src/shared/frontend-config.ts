// Адреса платформы для страниц и загрузчика (config.json рядом со статикой): API сервера игр и origin каждой игры.
// Каждая игра живёт на своём origin (ТЗ 6: snowcraft.<домен>), чтобы хранилища игр не пересекались.
// В продакшене файл собирает Caddy из переменных окружения, в разработке его отдаёт GameBoxServer.

export interface FrontendConfigData {
  /** Базовый адрес API и WebSocket сервера игр; пусто — тот же origin, что у страницы. */
  api?: string;
  /** Адрес страницы каждой игры на её собственном origin. */
  games?: Record<string, string>;
}

export class FrontendConfig {
  constructor(private readonly data: FrontendConfigData, private readonly base: string) {}

  /** Конфигурация по адресу base (каталог платформы или origin игры). Без файла — значения по умолчанию. */
  static async load(base: string): Promise<FrontendConfig> {
    try {
      const res = await fetch(new URL('config.json', base), { credentials: 'omit', cache: 'no-cache' });
      if (res.ok) return new FrontendConfig((await res.json()) as FrontendConfigData, base);
    } catch {
      // нет сети или файла — работаем на одном origin, как раньше
    }
    return new FrontendConfig({}, base);
  }

  /** Адрес API: из конфигурации или origin страницы. */
  apiBase(pageOrigin: string): string {
    return (this.data.api || pageOrigin).replace(/\/$/, '');
  }

  /** Адрес страницы игры: её собственный origin, а без настройки — путь games/<id>/ на платформе. */
  gameUrl(game: string): string {
    const configured = this.data.games?.[game];
    return configured ? new URL(configured).toString() : new URL(`games/${encodeURIComponent(game)}/`, this.base).toString();
  }
}
