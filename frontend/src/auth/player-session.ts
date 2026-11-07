// Сессия игрока: держит токены, обновляет их до истечения, при необходимости заводит гостя.
// Хранение — GuestSession (sessionStorage вкладки, в iframe с фолбэком на память).
import { IdentityClient } from './identity-client';
import { TokenSet, type PlayerTokens } from './token-set';

export interface TokenStore {
  tokens: PlayerTokens | null;
}

export class PlayerSession {
  private pending: Promise<PlayerTokens> | null = null;

  constructor(private readonly identity: IdentityClient, private readonly store: TokenStore) {}

  get current(): PlayerTokens | null {
    return this.store.tokens;
  }

  /** Действующий токен: свежий как есть, иначе обновлённый, иначе новый гость. */
  ensure(): Promise<PlayerTokens> {
    const t = this.store.tokens;
    if (TokenSet.isFresh(t)) return Promise.resolve(t);
    this.pending ??= this.renew(t).finally(() => { this.pending = null; });
    return this.pending;
  }

  async login(): Promise<PlayerTokens> {
    const t = await this.identity.loginWithPopup();
    this.store.tokens = t;
    return t;
  }

  /** Выйти из аккаунта на этой странице: дальше игра продолжается гостем. */
  forget(): void {
    this.store.tokens = null;
  }

  private async renew(t: PlayerTokens | null): Promise<PlayerTokens> {
    if (t?.refreshToken) {
      try {
        const next = await this.identity.refresh(t.refreshToken);
        this.store.tokens = next;
        return next;
      } catch {
        // refresh отозван (сброс пароля, удаление аккаунта) — начинаем гостем
      }
    }
    const guest = await this.identity.guest(null);
    this.store.tokens = guest;
    return guest;
  }
}
