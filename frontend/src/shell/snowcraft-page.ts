// Страница игры SnowCraft на платформе: меню режимов, приглашение по ссылке, быстрая игра, соло с проверкой результата.
// Работает и на сайте платформы, и внутри iframe на стороннем сайте (тогда ссылки-приглашения строит загрузчик).
import { IdentityClient } from '../auth/identity-client';
import { IdentityError } from '../auth/identity-error';
import { PlayerSession } from '../auth/player-session';
import { FrontendConfig } from '../shared/frontend-config';
import { GameBoxMessages } from '../shared/messages';
import { GuestSession } from './guest-session';
import { HostBridge } from './host-bridge';
import { LeaderboardView } from './leaderboard-view';
import type {
  GameBoxApi, GameBoxApiErrorLike, GameEvent, GameInstance, RoomTicket, SnowCraftPlatformGlobal, SoloResultResponse, SoloRun,
} from './snowcraft-platform';

class PageText {
  static readonly searching = 'Ищем соперника…';
  static readonly notFound = 'Соперник пока не нашёлся. Сыграйте с компьютером или попробуйте ещё раз.';
  static readonly creating = 'Создаём комнату…';
  static readonly joining = 'Подключаемся к комнате друга…';
  static readonly inviteHint = 'Отправьте ссылку другу. Комната ждёт 10 минут.';
  static readonly copied = 'Ссылка скопирована';
  static readonly verifying = (score: number) => `Ваш результат: ${score}. Проверяем на сервере…`;
  static readonly verifiedGuest = (score: number) => `Сервер подтвердил результат: ${score}. Результаты гостей в таблицу не попадают.`;
  static readonly verifiedStored = (r: SoloResultResponse) =>
    r.improved
      ? `Новый рекорд: ${r.score}! Вы на ${r.rank}-м месте в таблице.`
      : `Результат ${r.score} подтверждён. Ваш рекорд — ${r.best} (${r.rank}-е место).`;
  static readonly loginFailed = 'Не удалось войти: проверьте ник (2–24 символа).';
  static readonly identityFailed = (message: string) => `Вход не выполнен: ${message}`;
  static readonly loggedOut = 'Вы вышли из аккаунта и играете гостем.';
  static readonly loggedOutLocally = (blocked: boolean) =>
    `Вы играете гостем, но сессия на сервере входа осталась${blocked ? ': браузер заблокировал окно выхода' : ''}. Завершить её можно кнопкой «Выйти» на странице «Аккаунт».`;
  static readonly signIn = 'Войти';
  static readonly signOut = 'Выйти';
  static readonly loggedIn = (nick: string) => `Вы вошли как ${nick}.`;
  static readonly rejected = (reason: string) => `Сервер не подтвердил результат (${reason}).`;
  static readonly offline = 'Сервер недоступен: можно играть с компьютером.';
}

export class SnowCraftPage {
  static readonly GAME = 'snowcraft';

  private readonly params = new URLSearchParams(window.location.search);
  private readonly bridge = new HostBridge(this.params);
  private readonly session = new GuestSession();
  private readonly api: GameBoxApi;
  private current: GameInstance | null = null;
  private quickAbort: AbortController | null = null;
  private lastRun: SoloRun | null = null;
  private unsavedRun: SoloRun | null = null;
  private devAccounts = false;
  private identity: PlayerSession | null = null;
  private readonly board: LeaderboardView;

  private readonly el = {
    app: SnowCraftPage.$('#app'),
    menu: SnowCraftPage.$('#menu'),
    stage: SnowCraftPage.$('#stage'),
    game: SnowCraftPage.$('#game'),
    status: SnowCraftPage.$('#status'),
    invite: SnowCraftPage.$('#invite'),
    inviteUrl: SnowCraftPage.$<HTMLInputElement>('#invite-url'),
    copy: SnowCraftPage.$<HTMLButtonElement>('#btn-copy'),
    solo: SnowCraftPage.$<HTMLButtonElement>('#btn-solo'),
    friend: SnowCraftPage.$<HTMLButtonElement>('#btn-friend'),
    quick: SnowCraftPage.$<HTMLButtonElement>('#btn-quick'),
    cancel: SnowCraftPage.$<HTMLButtonElement>('#btn-cancel'),
    back: SnowCraftPage.$<HTMLButtonElement>('#btn-back'),
    result: SnowCraftPage.$('#result'),
    resultText: SnowCraftPage.$('#result-text'),
    save: SnowCraftPage.$<HTMLButtonElement>('#btn-save'),
    nick: SnowCraftPage.$('#nick'),
    login: SnowCraftPage.$<HTMLFormElement>('#login'),
    loginNick: SnowCraftPage.$<HTMLInputElement>('#login-nick'),
    leaderboard: SnowCraftPage.$('#leaderboard'),
    account: SnowCraftPage.$('#btn-account'),
    accountPage: SnowCraftPage.$<HTMLAnchorElement>('#link-account'),
  };

  constructor(private readonly platform: SnowCraftPlatformGlobal) {
    // адрес API уточняется из config.json в start(); до этого — meta или свой origin
    const apiBase = document.querySelector<HTMLMetaElement>('meta[name="gamebox-api"]')?.content || window.location.origin;
    this.api = new platform.GameBoxApi({ baseUrl: apiBase });
    const saved = this.session.player;
    if (saved) {
      this.api.token = saved.token;
      this.api.player = saved;
    }
    document.documentElement.dataset.theme = this.params.get('theme') === 'dark' ? 'dark' : 'light';
    document.documentElement.classList.toggle('embedded', this.bridge.embedded);
    this.board = new LeaderboardView(this.el.leaderboard, this.api, SnowCraftPage.GAME);
  }

  static $<T extends HTMLElement = HTMLElement>(selector: string): T {
    const node = document.querySelector<T>(selector);
    if (!node) throw new Error(`Нет элемента ${selector}`);
    return node;
  }

  /** Кликабельный div (role="button"): щелчок, Enter и пробел. */
  static onActivate(el: HTMLElement, fn: () => void): void {
    el.addEventListener('click', fn);
    el.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        fn();
      }
    });
  }

  async start(): Promise<void> {
    this.el.solo.addEventListener('click', () => this.playSolo());
    this.el.friend.addEventListener('click', () => void this.inviteFriend());
    this.el.quick.addEventListener('click', () => void this.quickMatch());
    this.el.cancel.addEventListener('click', () => this.cancelQuick());
    this.el.back.addEventListener('click', () => this.toMenu());
    this.el.copy.addEventListener('click', () => void this.copyInvite());
    this.bridge.on('command', (msg) => {
      if (msg.type === 'command' && msg.command === 'start' && !this.current) this.playSolo();
    });
    this.bridge.watchHeight(this.el.app);
    this.bridge.send({ type: 'ready', game: SnowCraftPage.GAME });
    this.el.save.addEventListener('click', () => this.offerLogin());
    this.el.login.addEventListener('submit', (e) => {
      e.preventDefault();
      void this.login(this.el.loginNick.value);
    });
    SnowCraftPage.onActivate(this.el.account, () => void this.toggleAccount());
    // страница игры живёт на своём origin, API — на домене сервера игр (config.json)
    const config = await FrontendConfig.load(`${window.location.origin}/`);
    if (!document.querySelector<HTMLMetaElement>('meta[name="gamebox-api"]')?.content) {
      this.api.baseUrl = config.apiBase(window.location.origin);
    }
    const methods = await this.api.authMethods();
    this.devAccounts = Boolean(methods.devAccount);
    if (methods.identity) {
      // токены выдаёт Identity Server: гость — сразу, аккаунт — во всплывающем окне (ТЗ 5)
      const client = new IdentityClient(methods.identity, methods.clientId ?? 'gamebox-web', `${window.location.origin}/auth/callback.html`);
      this.identity = new PlayerSession(client, this.session);
      // страница аккаунта Identity: ник, пароль, способы входа, удаление
      this.el.accountPage.href = methods.identity;
      this.api.auth = this.identity;
      if (this.session.tokens) this.api.player = this.session.tokens;
    }
    this.updateLogin();
    this.showNick();
    this.board.show('solo');
    if (this.identity) {
      // гость появляется сразу: ник виден до первой игры
      void this.api.ensureGuest().then(() => { this.showNick(); this.updateLogin(); }).catch(() => undefined);
    }

    const room = this.params.get('room');
    if (GameBoxMessages.isRoomCode(room)) void this.joinFriend(room);
    else if (this.params.get('mode') === 'solo') this.playSolo();
  }

  /* ---------- режимы ---------- */

  playSolo(): void {
    this.mountGame(() => this.platform.mountSolo(this.el.game, { onEvent: (e) => this.onSoloEvent(e) }));
  }

  async inviteFriend(): Promise<void> {
    this.setBusy(true, PageText.creating);
    try {
      const t = await this.api.createRoom(SnowCraftPage.GAME, 'duel');
      this.afterGuest();
      this.session.rememberTicket(t);
      const url = (await this.bridge.requestInviteLink(t.code)) ?? SnowCraftPage.platformInviteUrl(t.code);
      this.el.inviteUrl.value = url;
      this.el.invite.hidden = false;
      this.setBusy(false, PageText.inviteHint);
      this.startDuel(t, false);
    } catch (err) {
      this.fail(err);
    }
  }

  async joinFriend(code: string): Promise<void> {
    this.setBusy(true, PageText.joining);
    try {
      const saved = this.session.ticketFor(code);
      const t = saved ?? (await this.api.joinRoom(code));
      this.afterGuest();
      this.session.rememberTicket(t);
      this.setBusy(false, '');
      this.startDuel(t, false);
    } catch (err) {
      this.fail(err);
    }
  }

  async quickMatch(): Promise<void> {
    this.quickAbort = new AbortController();
    this.setBusy(true, PageText.searching);
    this.el.cancel.hidden = false;
    try {
      const r = await this.api.quickMatch(SnowCraftPage.GAME, 'duel', this.quickAbort.signal);
      this.afterGuest();
      this.el.cancel.hidden = true;
      if (r.status === 'matched' && r.code && r.ticket) {
        this.setBusy(false, '');
        this.startDuel({ code: r.code, ticket: r.ticket, seat: r.seat, expiresAt: new Date(Date.now() + 600_000).toISOString() }, true);
      } else {
        this.setBusy(false, r.status === 'timeout' ? PageText.notFound : '');
      }
    } catch (err) {
      this.el.cancel.hidden = true;
      if ((err as Error).name === 'AbortError') this.setBusy(false, '');
      else this.fail(err);
    } finally {
      this.quickAbort = null;
    }
  }

  cancelQuick(): void {
    this.quickAbort?.abort();
    void this.api.cancelQuickMatch();
  }

  private startDuel(t: RoomTicket, autoReady: boolean): void {
    this.mountGame(() =>
      this.platform.mountDuel(this.el.game, {
        wsUrl: this.api.wsUrl(t.ticket),
        autoReady,
        onEvent: (e) => this.onDuelEvent(e),
      }),
    );
  }

  /* ---------- события игр ---------- */

  private onSoloEvent(e: GameEvent): void {
    if (e.type !== 'gameOver') return;
    this.lastRun = e.run as SoloRun;
    void this.verifySolo(this.lastRun);
  }

  /** Серверная проверка соло: сервер повторяет партию по seed и логу ввода (FR-4). */
  private async verifySolo(run: SoloRun): Promise<void> {
    this.showResult(PageText.verifying(run.score));
    try {
      const r = await this.api.submitSolo(run);
      this.afterGuest();
      if (!r.accepted) {
        this.showResult(PageText.rejected(r.reason ?? 'unknown'));
      } else if (r.stored) {
        this.unsavedRun = null;
        this.showResult(PageText.verifiedStored(r));
        void this.board.refresh();
      } else {
        // Гость: прогон остаётся в памяти страницы и отправляется заново после входа (FR-4).
        this.unsavedRun = run;
        this.showResult(PageText.verifiedGuest(r.score), this.devAccounts || this.identity !== null);
      }
      this.bridge.send({ type: 'result', mode: 'solo', score: r.score, round: r.round, verified: r.accepted });
    } catch {
      this.showResult(PageText.offline);
    }
  }

  /* ---------- вход ---------- */

  private offerLogin(): void {
    if (this.identity) {
      void this.loginWithIdentity();
      return;
    }
    this.el.login.hidden = false;
    this.el.loginNick.focus();
    this.el.login.scrollIntoView({ block: 'nearest' });
  }

  /** Тестовый вход аккаунтом; после входа несохранённый соло-прогон отправляется от имени аккаунта. */
  private async login(nick: string): Promise<void> {
    try {
      const p = await this.api.devLogin(nick.trim());
      this.session.player = p;
      this.showNick();
      this.updateLogin();
      this.el.status.textContent = PageText.loggedIn(p.nick);
      void this.board.refresh();
      if (this.unsavedRun) await this.verifySolo(this.unsavedRun);
    } catch {
      this.el.status.textContent = PageText.loginFailed;
    }
  }

  /** Вход аккаунтом через Identity (окно входа); после входа несохранённый соло-прогон отправляется от аккаунта. */
  private async loginWithIdentity(): Promise<void> {
    if (!this.identity) return;
    try {
      const t = await this.identity.login();
      this.api.token = t.token;
      this.api.player = t;
      this.showNick();
      this.updateLogin();
      this.el.status.textContent = PageText.loggedIn(t.nick);
      void this.board.refresh();
      if (this.unsavedRun) await this.verifySolo(this.unsavedRun);
    } catch (err) {
      if (err instanceof IdentityError && err.code === 'popup_closed') return;
      this.el.status.textContent = PageText.identityFailed(err instanceof Error ? err.message : String(err));
    }
  }

  private async toggleAccount(): Promise<void> {
    if (!this.identity) return;
    if (this.api.isGuest) {
      await this.loginWithIdentity();
      return;
    }
    const loggingOut = this.identity.logout(); // окно выхода открывается сразу, в обработчике щелчка
    this.api.token = null;
    this.api.player = null;
    let status: string = PageText.loggedOut;
    try {
      await loggingOut;
    } catch (err) {
      // токены вкладки уже забыты и отозваны; не завершился только вход на сервере Identity
      status = PageText.loggedOutLocally(err instanceof IdentityError && err.code === 'popup_blocked');
    }
    await this.api.ensureGuest();
    this.showNick();
    this.updateLogin();
    this.el.status.textContent = status;
    void this.board.refresh();
  }

  private updateLogin(): void {
    this.el.login.hidden = this.identity !== null || !this.devAccounts || !this.api.isGuest;
    this.el.account.hidden = this.identity === null;
    this.el.accountPage.hidden = this.identity === null || this.api.isGuest;
    this.el.account.textContent = this.api.isGuest ? PageText.signIn : PageText.signOut;
  }

  private onDuelEvent(e: GameEvent): void {
    if (e.type === 'matchStart') {
      this.el.invite.hidden = true;
      this.bridge.send({ type: 'matchStart', mode: 'duel' });
    } else if (e.type === 'matchEnd') {
      this.bridge.send({ type: 'matchEnd', mode: 'duel', won: Boolean(e.won), draw: Boolean(e.draw) });
      window.setTimeout(() => void this.board.refresh(), 1500); // матч записывается в фоне
    } else if (e.type === 'exit') {
      this.toMenu();
    }
  }

  /* ---------- экраны ---------- */

  private mountGame(create: () => GameInstance): void {
    this.unmount();
    this.el.menu.hidden = true;
    this.el.stage.hidden = false;
    this.el.leaderboard.hidden = true;
    this.el.login.hidden = true;
    this.showResult('');
    this.current = create();
  }

  private unmount(): void {
    if (!this.current) return;
    try { this.current.destroy(); } catch { /* уже уничтожена */ }
    this.current = null;
  }

  toMenu(): void {
    this.unmount();
    this.el.stage.hidden = true;
    this.el.menu.hidden = false;
    this.el.invite.hidden = true;
    this.el.leaderboard.hidden = false;
    this.updateLogin();
    void this.board.refresh();
    this.setBusy(false, this.el.status.textContent ?? '');
  }

  private setBusy(busy: boolean, text: string): void {
    for (const b of [this.el.solo, this.el.friend, this.el.quick]) b.disabled = busy;
    this.el.status.textContent = text;
  }

  private showResult(text: string, offerSave = false): void {
    this.el.resultText.textContent = text;
    this.el.save.hidden = !offerSave;
    this.el.result.hidden = !text;
  }

  private fail(err: unknown): void {
    const e = err as Partial<GameBoxApiErrorLike>;
    const text = e.code ? this.platform.NetProtocol.errorText(e.code) : PageText.offline;
    this.toMenu();
    this.setBusy(false, text);
  }

  private afterGuest(): void {
    if (this.api.player && !this.identity) this.session.player = this.api.player;
    this.showNick();
  }

  private showNick(): void {
    const p = this.api.player;
    this.el.nick.textContent = p ? `Вы играете как ${p.nick}${this.api.isGuest ? ' (гость)' : ''}` : '';
  }

  private async copyInvite(): Promise<void> {
    const url = this.el.inviteUrl.value;
    try {
      await navigator.clipboard.writeText(url);
    } catch {
      this.el.inviteUrl.select();
    }
    this.el.status.textContent = PageText.copied;
  }

  static platformInviteUrl(code: string): string {
    const url = new URL(window.location.href);
    url.search = '';
    url.hash = '';
    url.searchParams.set('room', code);
    return url.toString();
  }
}

class SnowCraftPageBoot {
  static run(): void {
    const platform = window.SnowCraftPlatform;
    if (!platform) {
      document.body.textContent = 'Не удалось загрузить игру.';
      return;
    }
    void new SnowCraftPage(platform).start();
  }
}

SnowCraftPageBoot.run();
