// Страница-обработчик входа и выхода (auth/callback.html): передаёт код авторизации (или подтверждение выхода) окну игры и закрывается.
// Код уходит только окну с тем же origin; обмен кода на токены делает окно игры (у него verifier PKCE).
import type { AuthCallbackMessage } from './auth-messages';

class AuthCallback {
  static run(): void {
    const params = new URLSearchParams(window.location.search);
    const message: AuthCallbackMessage = {
      gameboxAuth: 1,
      code: params.get('code'),
      state: params.get('state'),
      error: params.get('error'),
    };
    // код не должен оставаться в адресной строке и истории
    window.history.replaceState(null, '', window.location.pathname);
    if (window.opener && !window.opener.closed) {
      window.opener.postMessage(message, window.location.origin);
      window.setTimeout(() => window.close(), 100);
      return;
    }
    const text = document.getElementById('auth-text');
    if (text) text.textContent = message.code ? 'Вход выполнен. Вернитесь в окно игры.' : 'Вы вышли из аккаунта. Вернитесь в окно игры.';
  }
}

AuthCallback.run();
