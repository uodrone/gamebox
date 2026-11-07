// Тонкий загрузчик встраивания: один скрипт на сайте создаёт iframe нужной игры (ТЗ 6).
//
//   <div data-gamebox-game="snowcraft" data-gamebox-site="ВАШ_КЛЮЧ" data-gamebox-theme="light"></div>
//   <script src="https://ПЛАТФОРМА/embed.js" defer></script>
//
// Приглашение друга: игра присылает код комнаты, загрузчик добавляет к адресу ЭТОЙ страницы параметр sc_room
// и отдаёт ссылку обратно игре. Друг открывает ссылку → загрузчик видит sc_room → игра стартует в режиме присоединения.
// Серверного перенаправления нет (нет открытого редиректа), в ссылке нет токенов (ТЗ 3.2).
import { FrontendConfig } from '../shared/frontend-config';
import { GameBoxMessages, type GameToHostMessage, type HostToGameMessage } from '../shared/messages';

interface EmbedOptions {
  game: string;
  site: string | null;
  mode: string | null;
  theme: string | null;
  room: string | null;
  height: number | null;
}

/** Одна встроенная игра на странице. */
export class GameBoxEmbed {
  readonly iframe: HTMLIFrameElement;
  /** Origin игры (у каждой игры свой, ТЗ 6): только с него принимаются сообщения и на него отправляются команды. */
  private readonly gameOrigin: string;
  private readonly listeners = new Map<string, Array<(msg: GameToHostMessage) => void>>();
  private readonly onMessage = (e: MessageEvent): void => this.handleMessage(e);

  constructor(
    readonly host: HTMLElement,
    private readonly options: EmbedOptions,
    gameUrl: string,
  ) {
    const src = new URL(gameUrl);
    this.gameOrigin = src.origin;
    src.searchParams.set('embed', '1');
    src.searchParams.set('host', window.location.origin);
    if (options.site) src.searchParams.set('site', options.site);
    if (options.mode) src.searchParams.set('mode', options.mode);
    if (options.theme) src.searchParams.set('theme', options.theme);
    if (options.room) src.searchParams.set('room', options.room);

    const iframe = document.createElement('iframe');
    iframe.src = src.toString();
    iframe.title = `Игра ${options.game}`;
    iframe.allow = 'autoplay; fullscreen';
    iframe.setAttribute('allowfullscreen', '');
    iframe.loading = 'lazy';
    iframe.referrerPolicy = 'strict-origin-when-cross-origin';
    iframe.style.cssText = `display:block;width:100%;border:0;border-radius:12px;height:${options.height ?? 480}px;background:#eef5fb;`;
    this.iframe = iframe;
    host.replaceChildren(iframe);
    window.addEventListener('message', this.onMessage);
  }

  /** Подписка на события игры: ready, matchStart, matchEnd, result, invite. */
  on(type: GameToHostMessage['type'], fn: (msg: GameToHostMessage) => void): this {
    const list = this.listeners.get(type) ?? [];
    list.push(fn);
    this.listeners.set(type, list);
    return this;
  }

  /** Команда игре: старт или пауза. */
  command(command: 'start' | 'pause'): void {
    this.post({ gamebox: 1, type: 'command', command });
  }

  destroy(): void {
    window.removeEventListener('message', this.onMessage);
    this.iframe.remove();
  }

  private post(msg: HostToGameMessage): void {
    this.iframe.contentWindow?.postMessage(msg, this.gameOrigin);
  }

  private handleMessage(e: MessageEvent): void {
    if (e.origin !== this.gameOrigin || e.source !== this.iframe.contentWindow) return;
    if (!GameBoxMessages.isGameMessage(e.data)) return;
    const msg = e.data;
    if (msg.type === 'resize' && Number.isFinite(msg.height)) {
      this.iframe.style.height = `${Math.max(240, Math.min(2000, Math.round(msg.height)))}px`;
    } else if (msg.type === 'invite' && GameBoxMessages.isRoomCode(msg.code)) {
      this.post({ gamebox: 1, type: 'inviteLink', code: msg.code, url: GameBoxEmbedLoader.inviteUrl(msg.code) });
    }
    for (const fn of this.listeners.get(msg.type) ?? []) fn(msg);
    this.host.dispatchEvent(new CustomEvent(`gamebox:${msg.type}`, { detail: msg, bubbles: true }));
  }
}

/** Поиск контейнеров на странице и создание iframe. */
export class GameBoxEmbedLoader {
  static readonly instances: GameBoxEmbed[] = [];

  /** Адрес платформы: из data-gamebox-base или из адреса самого скрипта embed.js. */
  static platformBase(): string {
    const script = document.currentScript as HTMLScriptElement | null;
    const explicit = document.querySelector<HTMLElement>('[data-gamebox-base]')?.dataset.gameboxBase;
    if (explicit) return explicit;
    if (script?.src) return new URL('.', script.src).toString();
    return `${window.location.origin}/`;
  }

  /** Ссылка-приглашение на текущую страницу сайта с кодом комнаты. */
  static inviteUrl(code: string): string {
    const url = new URL(window.location.href);
    url.searchParams.set(GameBoxMessages.ROOM_PARAM, code);
    url.hash = '';
    return url.toString();
  }

  /** Код комнаты из адреса страницы; после чтения параметр убирается, чтобы обновление страницы не входило повторно. */
  static takeRoomFromUrl(): string | null {
    const url = new URL(window.location.href);
    const code = url.searchParams.get(GameBoxMessages.ROOM_PARAM);
    if (!GameBoxMessages.isRoomCode(code)) return null;
    url.searchParams.delete(GameBoxMessages.ROOM_PARAM);
    window.history.replaceState(window.history.state, '', url.toString());
    return code;
  }

  /** Создать iframe во всех контейнерах; адреса игр берутся из config.json платформы. */
  static async mountAll(base = GameBoxEmbedLoader.platformBase()): Promise<GameBoxEmbed[]> {
    const config = await FrontendConfig.load(base);
    const room = GameBoxEmbedLoader.takeRoomFromUrl();
    let roomUsed = false;
    document.querySelectorAll<HTMLElement>('[data-gamebox-game]').forEach((el) => {
      if (el.dataset.gameboxMounted) return;
      el.dataset.gameboxMounted = '1';
      const d = el.dataset;
      const height = Number(d.gameboxHeight);
      const game = d.gameboxGame ?? 'snowcraft';
      const embed = new GameBoxEmbed(el, {
        game,
        site: d.gameboxSite ?? null,
        mode: d.gameboxMode ?? null,
        theme: d.gameboxTheme ?? null,
        room: !roomUsed && room ? room : null, // приглашение относится к первой игре на странице
        height: Number.isFinite(height) && height > 0 ? height : null,
      }, config.gameUrl(game));
      roomUsed = roomUsed || Boolean(room);
      GameBoxEmbedLoader.instances.push(embed);
    });
    return GameBoxEmbedLoader.instances;
  }

  static autoStart(): void {
    const base = GameBoxEmbedLoader.platformBase(); // currentScript доступен только синхронно
    if (document.readyState === 'loading') {
      document.addEventListener('DOMContentLoaded', () => void GameBoxEmbedLoader.mountAll(base));
    } else {
      void GameBoxEmbedLoader.mountAll(base);
    }
  }
}

(window as unknown as { GameBox: unknown }).GameBox = { Embed: GameBoxEmbed, Loader: GameBoxEmbedLoader };
GameBoxEmbedLoader.autoStart();
