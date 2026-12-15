// Страница отдельной версии SnowCraft (без платформы и аккаунтов): игра с компьютером, дуэль с другом по ссылке,
// быстрая игра и таблица рекордов по нику, который игрок вводит после партии. Встраивается на сайт через embed.js.
import { GameBoxMessages } from '../shared/messages';
import { GuestSession } from '../shell/guest-session';
import { HostBridge } from '../shell/host-bridge';
import type {
  GameBoxApi, GameBoxApiErrorLike, GameEvent, GameInstance, RoomTicket, SnowCraftPlatformGlobal, SoloRun,
} from '../shell/snowcraft-platform';
import { NickBoardView } from './nick-board-view';
import { NickMemory } from './nick-memory';
import { NickScoresClient, type NickScoreResult } from './nick-scores-client';

class StandaloneText {
  static readonly searching = (seconds: number) => `Ищем соперника… ${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
  static readonly notFound = 'Соперник пока не нашёлся. Сыграйте с компьютером или попробуйте ещё раз.';
  static readonly searchMoved = 'Поиск соперника продолжается в другой вкладке.';
  static readonly creating = 'Создаём комнату…';
  static readonly joining = 'Подключаемся к комнате друга…';
  static readonly inviteHint = 'Отправьте ссылку другу. Комната ждёт 10 минут.';
  static readonly copied = 'Ссылка скопирована';
  static readonly finished = (score: number) => `Ваш результат: ${score}. Сохраните его в таблицу рекордов.`;
  static readonly zero = 'В этот раз без очков — в таблицу рекордов попадают результаты больше нуля. Попробуйте ещё!';
  static readonly saving = 'Проверяем партию на сервере и сохраняем…';
  static readonly stored = (r: NickScoreResult) =>
    r.improved
      ? `Новый рекорд для «${r.nick}»: ${r.score}! ${r.rank}-е место в таблице.`
      : `Результат ${r.score} подтверждён. Рекорд «${r.nick}» — ${r.best}${r.rank ? ` (${r.rank}-е место)` : ''}.`;
  static readonly blocked = 'Этот ник недоступен. Выберите другой.';
  static readonly taken = 'Этот ник уже занят другим игроком. Выберите другой.';
  static readonly rejected = 'Сервер не подтвердил результат партии, поэтому он не сохранён.';
  static readonly badNick = 'Такой ник нельзя использовать. Выберите другой.';
  static readonly nickLocked = 'Ник в дуэли не меняется: вернитесь в меню, смените ник и начните новую дуэль.';
  static readonly nickRules = 'Ник — от 2 до 24 символов: буквы, цифры, пробел и знаки _ - .';
  static readonly offline = 'Сервер недоступен: можно играть с компьютером.';
  static readonly tooMany = 'Слишком много попыток. Подождите минуту.';
}

export class StandalonePage {
  static readonly GAME = 'snowcraft';
  /** Сколько всего ищем соперника в быстрой игре, прежде чем предложить сыграть с компьютером. */
  static readonly QUICK_SEARCH_MS = 60_000;

  private readonly params = new URLSearchParams(window.location.search);
  private readonly bridge = new HostBridge(this.params);
  /** Гость — на браузер, а не на вкладку: новые вкладки не размножают игроков и их комнаты. */
  private readonly session = new GuestSession('browser');
  private readonly memory = new NickMemory();
  private readonly api: GameBoxApi;
  private readonly scores: NickScoresClient;
  private readonly board: NickBoardView;
  private current: GameInstance | null = null;
  private quickAbort: AbortController | null = null;
  private pendingRun: SoloRun | null = null;

  private readonly el = {
    app: StandalonePage.$('#app'),
    menu: StandalonePage.$('#menu'),
    stage: StandalonePage.$('#stage'),
    game: StandalonePage.$('#game'),
    status: StandalonePage.$('#status'),
    invite: StandalonePage.$('#invite'),
    inviteUrl: StandalonePage.$<HTMLInputElement>('#invite-url'),
    copy: StandalonePage.$<HTMLButtonElement>('#btn-copy'),
    solo: StandalonePage.$<HTMLButtonElement>('#btn-solo'),
    friend: StandalonePage.$<HTMLButtonElement>('#btn-friend'),
    quick: StandalonePage.$<HTMLButtonElement>('#btn-quick'),
    cancel: StandalonePage.$<HTMLButtonElement>('#btn-cancel'),
    back: StandalonePage.$<HTMLButtonElement>('#btn-back'),
    result: StandalonePage.$('#result'),
    resultText: StandalonePage.$('#result-text'),
    save: StandalonePage.$<HTMLFormElement>('#save'),
    saveNick: StandalonePage.$<HTMLInputElement>('#save-nick'),
    saveButton: StandalonePage.$<HTMLButtonElement>('#btn-save'),
    again: StandalonePage.$<HTMLButtonElement>('#btn-again'),
    nick: StandalonePage.$<HTMLInputElement>('#nick'),
    leaderboard: StandalonePage.$('#leaderboard'),
  };

  constructor(private readonly platform: SnowCraftPlatformGlobal) {
    // страница, API и WebSocket — на одном адресе
    this.api = new platform.GameBoxApi({ baseUrl: window.location.origin, nick: this.memory.nick || null });
    // прежний токен браузера (даже истёкший) — чтобы сервер продлил того же гостя;
    // готовым игроком он считается, только если токен действует и ник совпадает с полем (иначе соперник увидит прежний)
    const last = this.session.lastPlayer;
    if (last) {
      this.api.token = last.token;
      const fresh = this.session.player;
      this.api.player = fresh && (!this.memory.nick || fresh.nick === this.memory.nick) ? fresh : null;
    }
    this.scores = new NickScoresClient(this.api, StandalonePage.GAME);
    this.board = new NickBoardView(this.el.leaderboard, this.scores);
    document.documentElement.dataset.theme = this.params.get('theme') === 'dark' ? 'dark' : 'light';
    document.documentElement.classList.toggle('embedded', this.bridge.embedded);
  }

  static $<T extends HTMLElement = HTMLElement>(selector: string): T {
    const node = document.querySelector<T>(selector);
    if (!node) throw new Error(`Нет элемента ${selector}`);
    return node;
  }

  start(): void {
    this.el.solo.addEventListener('click', () => this.playSolo());
    this.el.friend.addEventListener('click', () => void this.inviteFriend());
    this.el.quick.addEventListener('click', () => void this.quickMatch());
    this.el.cancel.addEventListener('click', () => this.cancelQuick());
    this.el.back.addEventListener('click', () => this.toMenu());
    this.el.copy.addEventListener('click', () => void this.copyInvite());
    this.el.again.addEventListener('click', () => this.playSolo());
    this.el.save.addEventListener('submit', (e) => {
      e.preventDefault();
      void this.saveScore();
    });
    this.el.nick.value = this.memory.nick;
    this.el.nick.addEventListener('change', () => this.rememberNick(this.el.nick.value));
    this.bridge.on('command', (msg) => {
      if (msg.type === 'command' && msg.command === 'start' && !this.current) this.playSolo();
    });
    this.bridge.watchHeight(this.el.app);
    this.bridge.send({ type: 'ready', game: StandalonePage.GAME });
    void this.board.refresh();

    const room = this.params.get('room');
    if (GameBoxMessages.isRoomCode(room)) void this.joinFriend(room);
    else if (this.params.get('mode') === 'solo') this.playSolo();
  }

  /* ---------- режимы ---------- */

  playSolo(): void {
    this.mountGame(() => this.platform.mountSolo(this.el.game, { onEvent: (e) => this.onSoloEvent(e) }));
  }

  async inviteFriend(): Promise<void> {
    this.setBusy(true, StandaloneText.creating);
    try {
      const t = await this.api.createRoom(StandalonePage.GAME, 'duel');
      this.rememberGuest();
      this.session.rememberTicket(t);
      const url = (await this.bridge.requestInviteLink(t.code)) ?? StandalonePage.inviteUrl(t.code);
      this.el.inviteUrl.value = url;
      this.el.invite.hidden = false;
      this.setBusy(false, StandaloneText.inviteHint);
      this.startDuel(t, false);
    } catch (err) {
      this.fail(err);
    }
  }

  async joinFriend(code: string): Promise<void> {
    this.setBusy(true, StandaloneText.joining);
    try {
      const t = this.session.ticketFor(code) ?? (await this.api.joinRoom(code));
      this.rememberGuest();
      this.session.rememberTicket(t);
      this.setBusy(false, '');
      this.startDuel(t, false);
    } catch (err) {
      this.fail(err);
    }
  }

  /**
   * Быстрая игра: сервер держит запрос до QuickMatchWaitSeconds (15 с), а страница повторяет его до QUICK_SEARCH_MS,
   * чтобы двое, пришедшие с разницей больше 15 с, всё же встретились. Пока идёт поиск, на карточке крутится индикатор,
   * а в статусе идёт счётчик времени.
   */
  async quickMatch(): Promise<void> {
    const abort = new AbortController();
    this.quickAbort = abort;
    const started = Date.now();
    const tick = () => this.setBusy(true, StandaloneText.searching(Math.floor((Date.now() - started) / 1000)));
    tick();
    const ticker = window.setInterval(tick, 1000);
    this.el.quick.classList.add('is-searching');
    this.el.status.classList.add('is-searching');
    this.el.cancel.hidden = false;
    try {
      for (;;) {
        const r = await this.api.quickMatch(StandalonePage.GAME, 'duel', abort.signal);
        this.rememberGuest();
        if (r.status === 'matched' && r.code && r.ticket) {
          this.setBusy(false, '');
          this.startDuel({ code: r.code, ticket: r.ticket, seat: r.seat, expiresAt: new Date(Date.now() + 600_000).toISOString() }, true);
          return;
        }
        if (r.status === 'timeout' && Date.now() - started < StandalonePage.QUICK_SEARCH_MS) continue;
        // cancelled без нашей отмены — этот же гость начал поиск в другой вкладке
        this.setBusy(false, r.status === 'timeout' ? StandaloneText.notFound : StandaloneText.searchMoved);
        return;
      }
    } catch (err) {
      if ((err as Error).name === 'AbortError') this.setBusy(false, '');
      else this.fail(err);
    } finally {
      window.clearInterval(ticker);
      this.el.quick.classList.remove('is-searching');
      this.el.status.classList.remove('is-searching');
      this.el.cancel.hidden = true;
      if (this.quickAbort === abort) this.quickAbort = null;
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
    this.lockNick(true);
  }

  /** В комнате соперник уже видит ник, с которым вы вошли: сменить его можно только в меню, до новой дуэли. */
  private lockNick(locked: boolean): void {
    this.el.nick.disabled = locked;
    this.el.nick.title = locked ? StandaloneText.nickLocked : '';
  }

  /* ---------- результат соло ---------- */

  private onSoloEvent(e: GameEvent): void {
    if (e.type !== 'gameOver') return;
    const run = e.run as SoloRun;
    this.bridge.send({ type: 'result', mode: 'solo', score: run.score, round: run.round, verified: false });
    if (run.score <= 0) {
      this.pendingRun = null;
      this.showResult(StandaloneText.zero, false);
      return;
    }
    this.pendingRun = run;
    this.el.saveNick.value = this.memory.nick;
    this.showResult(StandaloneText.finished(run.score), true);
    if (!this.el.saveNick.value) this.el.saveNick.focus();
  }

  private async saveScore(): Promise<void> {
    const run = this.pendingRun;
    if (!run) return;
    const nick = this.el.saveNick.value.trim().replace(/\s+/g, ' ');
    if (!StandalonePage.validNick(nick)) {
      this.el.resultText.textContent = StandaloneText.nickRules;
      this.el.saveNick.focus();
      return;
    }
    this.el.saveButton.disabled = true;
    this.el.resultText.textContent = StandaloneText.saving;
    try {
      const r = await this.scores.submit(nick, run);
      this.rememberGuest();
      if (!r.accepted) {
        this.pendingRun = null;
        this.showResult(StandaloneText.rejected, false);
      } else if (!r.stored) {
        this.el.resultText.textContent = r.reason === 'nick_taken' ? StandaloneText.taken : StandaloneText.blocked;
        this.el.saveNick.focus();
      } else {
        this.pendingRun = null;
        this.rememberNick(r.nick);
        this.showResult(StandaloneText.stored(r), false);
        this.board.mark(r.nick);
        void this.board.refresh();
      }
      this.bridge.send({ type: 'result', mode: 'solo', score: r.score, round: r.round, verified: r.accepted });
    } catch (err) {
      const e = err as Partial<GameBoxApiErrorLike>;
      if (e.status === 422 || e.status === 400) this.el.resultText.textContent = e.status === 422 ? StandaloneText.badNick : StandaloneText.nickRules;
      else if (e.status === 429) this.el.resultText.textContent = StandaloneText.tooMany;
      else this.el.resultText.textContent = StandaloneText.offline;
    } finally {
      this.el.saveButton.disabled = false;
    }
  }

  /** Те же правила, что на сервере (длина и символы); слова проверяет сервер. */
  static validNick(nick: string): boolean {
    return nick.length >= 2 && nick.length <= 24 && /^[\p{L}\d _\-.]+$/u.test(nick);
  }

  private onDuelEvent(e: GameEvent): void {
    if (e.type === 'matchStart') {
      this.el.invite.hidden = true;
      this.bridge.send({ type: 'matchStart', mode: 'duel' });
    } else if (e.type === 'matchEnd') {
      this.bridge.send({ type: 'matchEnd', mode: 'duel', won: Boolean(e.won), draw: Boolean(e.draw) });
    } else if (e.type === 'exit') {
      this.toMenu();
    }
  }

  /* ---------- ник и сессия ---------- */

  /**
   * Ник для дуэлей (его видит соперник) и для таблицы. Новый ник — новый токен при следующей дуэли,
   * но тот же гость: прежний токен остаётся в api.token, и сервер продлевает игрока с новым ником.
   */
  private rememberNick(nick: string): void {
    const clean = nick.trim().replace(/\s+/g, ' ');
    if (clean === this.memory.nick) return;
    this.memory.nick = clean;
    this.el.nick.value = clean;
    this.api.nick = clean || null;
    this.api.player = null;
  }

  private rememberGuest(): void {
    if (this.api.player) this.session.player = this.api.player;
  }

  /* ---------- экраны ---------- */

  private mountGame(create: () => GameInstance): void {
    this.unmount();
    this.el.menu.hidden = true;
    this.el.stage.hidden = false;
    this.el.app.classList.add('is-playing');
    this.el.leaderboard.hidden = true;
    this.showResult('', false);
    this.current = create();
  }

  private unmount(): void {
    if (!this.current) return;
    try { this.current.destroy(); } catch { /* уже уничтожена */ }
    this.current = null;
    this.lockNick(false);
  }

  toMenu(): void {
    this.unmount();
    this.pendingRun = null;
    this.el.stage.hidden = true;
    this.el.menu.hidden = false;
    this.el.app.classList.remove('is-playing');
    this.el.invite.hidden = true;
    this.el.leaderboard.hidden = false;
    void this.board.refresh();
    this.setBusy(false, this.el.status.textContent ?? '');
  }

  private setBusy(busy: boolean, text: string): void {
    for (const b of [this.el.solo, this.el.friend, this.el.quick]) b.disabled = busy;
    this.el.status.textContent = text;
  }

  private showResult(text: string, offerSave: boolean): void {
    this.el.resultText.textContent = text;
    this.el.save.hidden = !offerSave;
    this.el.again.hidden = !text;
    this.el.result.hidden = !text;
  }

  private fail(err: unknown): void {
    const e = err as Partial<GameBoxApiErrorLike>;
    const text = e.code ? this.platform.NetProtocol.errorText(e.code) : StandaloneText.offline;
    this.toMenu();
    this.setBusy(false, text);
  }

  private async copyInvite(): Promise<void> {
    const url = this.el.inviteUrl.value;
    try {
      await navigator.clipboard.writeText(url);
    } catch {
      this.el.inviteUrl.select();
    }
    this.el.status.textContent = StandaloneText.copied;
  }

  static inviteUrl(code: string): string {
    const url = new URL(window.location.href);
    url.search = '';
    url.hash = '';
    url.searchParams.set('room', code);
    return url.toString();
  }
}

class StandalonePageBoot {
  static run(): void {
    const platform = window.SnowCraftPlatform;
    if (!platform) {
      document.body.textContent = 'Не удалось загрузить игру.';
      return;
    }
    new StandalonePage(platform).start();
  }
}

StandalonePageBoot.run();
