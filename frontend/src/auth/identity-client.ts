// Клиент Identity Server (OpenIddict): гостевой токен, вход аккаунтом во всплывающем окне (Authorization Code + PKCE),
// обновление токена. Вход во всплывающем окне, чтобы страница с игрой не перезагружалась (ТЗ 3.4).
import { AuthMessages, type AuthCallbackMessage } from './auth-messages';
import { IdentityError } from './identity-error';
import { Pkce } from './pkce';
import { TokenSet, type PlayerTokens, type TokenResponse } from './token-set';

export class IdentityClient {
  static readonly GUEST_GRANT = 'urn:gamebox:grant-type:guest';
  static readonly SCOPES = 'openid profile offline_access gamebox';
  static readonly POPUP_TIMEOUT_MS = 10 * 60_000;

  private readonly authority: string;

  constructor(authority: string, private readonly clientId: string, private readonly redirectUri: string) {
    this.authority = authority.endsWith('/') ? authority : `${authority}/`;
  }

  /** Гость: токен выдаётся сразу, без регистрации. */
  guest(nick: string | null): Promise<PlayerTokens> {
    const body = new URLSearchParams({ grant_type: IdentityClient.GUEST_GRANT, client_id: this.clientId, scope: 'gamebox offline_access' });
    if (nick) body.set('nick', nick);
    return this.token(body);
  }

  refresh(refreshToken: string): Promise<PlayerTokens> {
    return this.token(new URLSearchParams({ grant_type: 'refresh_token', client_id: this.clientId, refresh_token: refreshToken }));
  }

  /**
   * Вход аккаунтом: окно Identity (вход, регистрация, Google), возврат кода на страницу платформы auth/callback.html,
   * обмен кода на токены с проверкой PKCE и state. Окно открывается синхронно в обработчике щелчка.
   */
  async loginWithPopup(): Promise<PlayerTokens> {
    const popup = IdentityClient.openPopup();
    const verifier = Pkce.random();
    const state = Pkce.random(16);
    const url = new URL('connect/authorize', this.authority);
    url.search = new URLSearchParams({
      client_id: this.clientId,
      response_type: 'code',
      redirect_uri: this.redirectUri,
      scope: IdentityClient.SCOPES,
      state,
      code_challenge: await Pkce.challenge(verifier),
      code_challenge_method: 'S256',
    }).toString();
    popup.location.href = url.toString();
    const result = await IdentityClient.waitForCallback(popup, state);
    if (result.error || !result.code) throw new IdentityError(result.error ?? 'no_code', 'Вход не выполнен');
    const code = result.code;
    return this.token(new URLSearchParams({
      grant_type: 'authorization_code',
      client_id: this.clientId,
      code,
      redirect_uri: this.redirectUri,
      code_verifier: verifier,
    }));
  }

  /**
   * Выход: окно Identity завершает вход на сервере (cookie) и возвращается на auth/callback.html.
   * Без этого следующий «Войти» пустил бы без пароля. Окно открывается синхронно в обработчике щелчка.
   */
  async logoutWithPopup(): Promise<void> {
    const popup = IdentityClient.openPopup();
    const state = Pkce.random(16);
    const url = new URL('connect/endsession', this.authority);
    url.search = new URLSearchParams({ client_id: this.clientId, post_logout_redirect_uri: this.redirectUri, state }).toString();
    popup.location.href = url.toString();
    const result = await IdentityClient.waitForCallback(popup, state);
    if (result.error) throw new IdentityError(result.error, 'Выход на сервере входа не выполнен');
  }

  /** Отзыв refresh-токена (RFC 7009): после выхода им уже нельзя получить новый токен аккаунта. Ошибки не мешают выходу. */
  async revoke(refreshToken: string): Promise<void> {
    try {
      await fetch(new URL('connect/revoke', this.authority), {
        method: 'POST',
        headers: { 'content-type': 'application/x-www-form-urlencoded' },
        body: new URLSearchParams({ client_id: this.clientId, token: refreshToken, token_type_hint: 'refresh_token' }),
      });
    } catch {
      // сервер входа недоступен — токен истечёт сам
    }
  }

  private static openPopup(): Window {
    const popup = window.open('about:blank', 'gamebox-login', 'width=480,height=720,menubar=no,toolbar=no');
    if (!popup) throw new IdentityError('popup_blocked', 'Браузер заблокировал окно входа. Разрешите всплывающие окна для этого сайта.');
    return popup;
  }

  private static waitForCallback(popup: Window, state: string): Promise<AuthCallbackMessage> {
    return new Promise((resolve, reject) => {
      const cleanup = (): void => {
        window.removeEventListener('message', onMessage);
        window.clearInterval(closedTimer);
        window.clearTimeout(timeout);
      };
      const onMessage = (e: MessageEvent): void => {
        if (e.origin !== window.location.origin || !AuthMessages.isCallback(e.data)) return;
        if (e.data.state !== state) return;
        cleanup();
        popup.close();
        resolve(e.data);
      };
      const closedTimer = window.setInterval(() => {
        if (popup.closed) {
          cleanup();
          reject(new IdentityError('popup_closed', 'Окно входа закрыто'));
        }
      }, 500);
      const timeout = window.setTimeout(() => {
        cleanup();
        reject(new IdentityError('timeout', 'Вход не завершён вовремя'));
      }, IdentityClient.POPUP_TIMEOUT_MS);
      window.addEventListener('message', onMessage);
    });
  }

  private async token(body: URLSearchParams): Promise<PlayerTokens> {
    let res: Response;
    try {
      res = await fetch(new URL('connect/token', this.authority), {
        method: 'POST',
        headers: { 'content-type': 'application/x-www-form-urlencoded' },
        body,
      });
    } catch {
      throw new IdentityError('network', 'Сервер входа недоступен');
    }
    const data = (await res.json().catch(() => ({}))) as TokenResponse;
    if (!res.ok || !data.access_token) throw new IdentityError(data.error ?? `http_${res.status}`, data.error_description ?? 'Не удалось получить токен');
    return TokenSet.fromResponse(data);
  }
}
