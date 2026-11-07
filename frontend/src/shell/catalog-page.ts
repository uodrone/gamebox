// Каталог платформы: ссылки на игры ведут на их собственные origin (config.json). Без скрипта работают
// запасные ссылки games/<id>/ — на продакшене платформа перенаправляет их на домен игры.
import { FrontendConfig } from '../shared/frontend-config';

class CatalogPage {
  static async start(): Promise<void> {
    const config = await FrontendConfig.load(new URL('.', window.location.href).toString());
    document.querySelectorAll<HTMLAnchorElement>('a[data-game-link]').forEach((a) => {
      a.href = config.gameUrl(a.dataset.gameLink ?? '');
    });
  }
}

void CatalogPage.start();
