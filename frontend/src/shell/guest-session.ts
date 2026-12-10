// Сессия игрока: токены и билеты комнат переживают перезагрузку страницы игры,
// поэтому после обновления игрок возвращается на своё место в комнате (FR-5).
// Где хранится — решает страница: 'tab' — sessionStorage (своя на вкладку, платформа с Identity),
// 'browser' — localStorage (один гость на браузер: вкладки не размножают игроков, отдельная версия игры).
// В iframe хранилище может быть недоступно (политика браузера) — тогда только память.
import type { PlayerTokens, } from '../auth/token-set';
import type { TokenStore } from '../auth/player-session';
import type { GuestPlayer, RoomTicket } from './snowcraft-platform';

interface SessionMemory {
  player: GuestPlayer | null;
  tokens: PlayerTokens | null;
  tickets: Record<string, RoomTicket>;
}

export type GuestSessionScope = 'tab' | 'browser';

export class GuestSession implements TokenStore {
  private static readonly KEY = 'gamebox.session.v2';
  private memory: SessionMemory = { player: null, tokens: null, tickets: {} };

  constructor(private readonly scope: GuestSessionScope = 'tab') {
    try {
      const raw = this.storage()?.getItem(GuestSession.KEY);
      if (raw) this.memory = { ...this.memory, ...(JSON.parse(raw) as Partial<SessionMemory>) };
    } catch {
      // хранилище недоступно: работаем в памяти
    }
  }

  /** Игрок, выданный сервером игр без Identity, с токеном, который ещё действует. */
  get player(): GuestPlayer | null {
    const p = this.memory.player;
    return p && Date.parse(p.expiresAt) - Date.now() > 60_000 ? p : null;
  }

  set player(p: GuestPlayer | null) {
    this.memory.player = p;
    this.save();
  }

  /** Последний выданный гость, даже с истёкшим токеном: по нему сервер продлевает того же игрока. */
  get lastPlayer(): GuestPlayer | null {
    return this.memory.player;
  }

  /** Токены Identity Server (access + refresh). */
  get tokens(): PlayerTokens | null {
    return this.memory.tokens;
  }

  set tokens(t: PlayerTokens | null) {
    this.memory.tokens = t;
    this.save();
  }

  ticketFor(code: string): RoomTicket | null {
    const t = this.memory.tickets[code];
    return t && Date.parse(t.expiresAt) > Date.now() ? t : null;
  }

  rememberTicket(t: RoomTicket): void {
    const now = Date.now();
    for (const [code, old] of Object.entries(this.memory.tickets)) {
      if (Date.parse(old.expiresAt) <= now) delete this.memory.tickets[code];
    }
    this.memory.tickets[t.code] = t;
    this.save();
  }

  private storage(): Storage | null {
    try {
      return this.scope === 'browser' ? window.localStorage : window.sessionStorage;
    } catch {
      return null;
    }
  }

  private save(): void {
    try {
      this.storage()?.setItem(GuestSession.KEY, JSON.stringify(this.memory));
    } catch {
      // нет хранилища — не страшно
    }
  }
}
