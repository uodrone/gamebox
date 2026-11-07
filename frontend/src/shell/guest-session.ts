// Гостевая сессия в пределах вкладки: токен и билеты комнат переживают перезагрузку страницы игры,
// поэтому после обновления игрок возвращается на своё место в комнате (FR-5).
// sessionStorage на origin платформы; в iframe он может быть недоступен (политика браузера) — тогда только память.
import type { GuestPlayer, RoomTicket } from './snowcraft-platform';

export class GuestSession {
  private static readonly KEY = 'gamebox.session.v1';
  private memory: { player: GuestPlayer | null; tickets: Record<string, RoomTicket> } = { player: null, tickets: {} };

  constructor() {
    try {
      const raw = window.sessionStorage.getItem(GuestSession.KEY);
      if (raw) this.memory = { ...this.memory, ...(JSON.parse(raw) as typeof this.memory) };
    } catch {
      // хранилище недоступно: работаем в памяти
    }
  }

  get player(): GuestPlayer | null {
    const p = this.memory.player;
    return p && Date.parse(p.expiresAt) - Date.now() > 60_000 ? p : null;
  }

  set player(p: GuestPlayer | null) {
    this.memory.player = p;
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

  private save(): void {
    try {
      window.sessionStorage.setItem(GuestSession.KEY, JSON.stringify(this.memory));
    } catch {
      // нет хранилища — не страшно
    }
  }
}
