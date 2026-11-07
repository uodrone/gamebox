// HTTP API платформы GameBox: гостевой вход, комнаты по ссылке, быстрая игра, проверка соло-результата.
// Токен живёт только в памяти страницы: сторонние куки в iframe блокируются, хранилища не используем (ТЗ 5).

export class GameBoxApiError extends Error {
  constructor(status, code, message) {
    super(message || code);
    this.status = status;
    this.code = code;
  }
}

export class GameBoxApi {
  /** @param {{ baseUrl?: string, token?: string, nick?: string }} [options] */
  constructor(options = {}) {
    this.baseUrl = (options.baseUrl || (typeof location !== 'undefined' ? location.origin : '')).replace(/\/$/, '');
    this.token = options.token || null;
    this.player = null;
    this.nick = options.nick || null;
  }

  /** Адрес WebSocket шлюза для билета. */
  wsUrl(ticket) {
    return `${this.baseUrl.replace(/^http/, 'ws')}/ws?ticket=${encodeURIComponent(ticket)}`;
  }

  async request(method, path, body, { signal, auth = true } = {}) {
    const headers = { accept: 'application/json' };
    if (body !== undefined) headers['content-type'] = 'application/json';
    if (auth && this.token) headers.authorization = `Bearer ${this.token}`;
    let res;
    try {
      res = await fetch(`${this.baseUrl}${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body), signal });
    } catch (err) {
      if (err && err.name === 'AbortError') throw err;
      throw new GameBoxApiError(0, 'network', 'Нет соединения с сервером');
    }
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new GameBoxApiError(res.status, data.code || `http_${res.status}`, data.message);
    return data;
  }

  /** Гостевой вход: токен выдаётся сразу, без регистрации. */
  async ensureGuest() {
    if (this.token && this.player && Date.parse(this.player.expiresAt) - Date.now() > 60_000) return this.player;
    const r = await this.request('POST', '/api/auth/guest', { nick: this.nick }, { auth: false });
    this.token = r.token;
    this.player = r;
    return r;
  }

  /** Какие способы входа доступны (devAccount — только на сервере разработки). */
  async authMethods() {
    return this.request('GET', '/api/auth/methods', undefined, { auth: false }).catch(() => ({ guest: true, devAccount: false }));
  }

  /** Тестовый вход аккаунтом по нику (до появления Identity; только на сервере разработки). */
  async devLogin(nick) {
    const r = await this.request('POST', '/api/auth/dev-account', { nick }, { auth: false });
    this.token = r.token;
    this.player = r;
    return r;
  }

  get isGuest() {
    return !this.player || this.player.isGuest !== false;
  }

  /** Таблица лидеров: топ N и позиция текущего игрока. */
  async leaderboard(game, mode, limit = 10) {
    return this.request('GET', `/api/leaderboards/${encodeURIComponent(game)}/${encodeURIComponent(mode)}?limit=${limit | 0}`);
  }

  async createRoom(game, mode) {
    await this.ensureGuest();
    return this.request('POST', '/api/rooms', { game, mode });
  }

  async joinRoom(code) {
    await this.ensureGuest();
    return this.request('POST', `/api/rooms/${encodeURIComponent(code)}/join`, {});
  }

  /** Встать в очередь; ответ приходит, когда соперник найден или истекло время ожидания. */
  async quickMatch(game, mode, signal) {
    await this.ensureGuest();
    return this.request('POST', '/api/match/quick', { game, mode }, { signal });
  }

  async cancelQuickMatch() {
    if (!this.token) return null;
    return this.request('DELETE', '/api/match/quick').catch(() => null);
  }

  /** Отправить соло-прогон (seed + лог ввода) на серверную проверку. */
  async submitSolo(run) {
    await this.ensureGuest();
    return this.request('POST', '/api/results/solo', {
      game: run.game, seed: run.seed, endTick: run.endTick, log: run.log, score: run.score, version: run.version,
    });
  }
}
