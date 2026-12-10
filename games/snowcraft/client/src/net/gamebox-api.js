// HTTP API платформы GameBox: гостевой вход, комнаты по ссылке, быстрая игра, проверка соло-результата.
// Токен живёт только в памяти страницы: сторонние куки в iframe блокируются, хранилища не используем (ТЗ 5).

import { GameBoxApiError } from './gamebox-api-error.js';
import { NetProtocol } from './net-protocol.js';

export class GameBoxApi {
  /**
   * @param {{ baseUrl?: string, token?: string, nick?: string, auth?: { ensure(): Promise<object> } | null }} [options]
   * auth — сессия Identity Server: если задана, токены (гостевой и аккаунта) выдаёт Identity, а не сервер игр.
   */
  constructor(options = {}) {
    this.baseUrl = (options.baseUrl || (typeof location !== 'undefined' ? location.origin : '')).replace(/\/$/, '');
    this.token = options.token || null;
    this.player = null;
    this.nick = options.nick || null;
    this.auth = options.auth || null;
  }

  /** Адрес WebSocket шлюза для билета; v — версия протокола (сервер отклоняет устаревшие клиенты). */
  wsUrl(ticket) {
    return `${this.baseUrl.replace(/^http/, 'ws')}/ws?ticket=${encodeURIComponent(ticket)}&v=${NetProtocol.VERSION}`;
  }

  async request(method, path, body, { signal, auth = true } = {}) {
    if (auth && this.auth) await this.ensureGuest(); // токен Identity живёт 15 минут: обновляем перед запросом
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
    const data = res.status === 204 ? {} : await res.json().catch(() => ({}));
    if (!res.ok) throw new GameBoxApiError(res.status, data.code || `http_${res.status}`, data.detail || data.title);
    return data;
  }

  /**
   * Гостевой вход: токен выдаётся сразу, без регистрации. Прежний токен (даже истёкший) отправляется серверу —
   * он продлевает гостя с тем же player_id, поэтому смена ника и продление не создают нового игрока.
   */
  async ensureGuest() {
    if (this.auth) {
      const t = await this.auth.ensure();
      this.token = t.token;
      this.player = t;
      return t;
    }
    if (this.token && this.player && Date.parse(this.player.expiresAt) - Date.now() > 60_000) return this.player;
    const body = this.token ? { nick: this.nick, token: this.token } : { nick: this.nick };
    const r = await this.request('POST', '/api/v1/guest-sessions', body, { auth: false });
    this.token = r.token;
    this.player = r;
    return r;
  }

  /** Какие способы входа доступны (devAccount — только на сервере разработки). */
  async authMethods() {
    return this.request('GET', '/api/v1/auth-methods', undefined, { auth: false }).catch(() => ({ guest: true, devAccount: false }));
  }

  /** Тестовый вход аккаунтом по нику (до появления Identity; только на сервере разработки). */
  async devLogin(nick) {
    const r = await this.request('POST', '/api/v1/dev-sessions', { nick }, { auth: false });
    this.token = r.token;
    this.player = r;
    return r;
  }

  get isGuest() {
    return !this.player || this.player.isGuest !== false;
  }

  /** Таблица лидеров: топ N и позиция текущего игрока. */
  async leaderboard(game, mode, limit = 10) {
    return this.request('GET', `/api/v1/leaderboards/${encodeURIComponent(game)}/${encodeURIComponent(mode)}?limit=${limit | 0}`);
  }

  async createRoom(game, mode) {
    await this.ensureGuest();
    return this.request('POST', '/api/v1/rooms', { game, mode });
  }

  async joinRoom(code) {
    await this.ensureGuest();
    return this.request('POST', `/api/v1/rooms/${encodeURIComponent(code)}/seats`, {});
  }

  /** Встать в очередь; ответ приходит, когда соперник найден или истекло время ожидания. */
  async quickMatch(game, mode, signal) {
    await this.ensureGuest();
    return this.request('POST', '/api/v1/quick-matches', { game, mode }, { signal });
  }

  async cancelQuickMatch() {
    if (!this.token) return null;
    return this.request('DELETE', '/api/v1/quick-matches/current').catch(() => null);
  }

  /** Отправить соло-прогон (seed + лог ввода) на серверную проверку. */
  async submitSolo(run) {
    await this.ensureGuest();
    return this.request('POST', '/api/v1/solo-results', {
      game: run.game, seed: run.seed, endTick: run.endTick, log: run.log, score: run.score, version: run.version,
    });
  }
}
