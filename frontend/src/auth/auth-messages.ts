// Сообщение страницы-обработчика входа (auth/callback.html) окну игры.

export interface AuthCallbackMessage {
  gameboxAuth: 1;
  code: string | null;
  state: string | null;
  error: string | null;
}

export class AuthMessages {
  static isCallback(data: unknown): data is AuthCallbackMessage {
    return typeof data === 'object' && data !== null && (data as { gameboxAuth?: unknown }).gameboxAuth === 1;
  }
}
