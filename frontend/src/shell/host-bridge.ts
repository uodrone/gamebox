// Сторона iframe в обмене postMessage с сайтом-встройщиком.
import { GameBoxMessages, type GameToHostMessage, type HostToGameMessage } from '../shared/messages';

type Distribute<T> = T extends unknown ? Omit<T, 'gamebox'> : never;
export type OutgoingMessage = Distribute<GameToHostMessage>;

export class HostBridge {
  readonly embedded: boolean;
  private readonly hostOrigin: string | null;
  private readonly handlers = new Map<string, Array<(msg: HostToGameMessage) => void>>();
  private resizeObserver: ResizeObserver | null = null;

  constructor(params: URLSearchParams) {
    this.embedded = window.parent !== window && params.get('embed') === '1';
    this.hostOrigin = HostBridge.parseOrigin(params.get('host'));
    if (this.embedded && this.hostOrigin) {
      window.addEventListener('message', (e) => this.receive(e));
    }
  }

  /** Origin сайта-встройщика: принимаем только корректный http(s)-origin. */
  static parseOrigin(value: string | null): string | null {
    if (!value) return null;
    try {
      const u = new URL(value);
      return (u.protocol === 'https:' || u.protocol === 'http:') && u.origin === value.replace(/\/$/, '') ? u.origin : null;
    } catch {
      return null;
    }
  }

  get canTalk(): boolean {
    return this.embedded && this.hostOrigin !== null;
  }

  send(msg: OutgoingMessage): void {
    if (!this.canTalk || !this.hostOrigin) return;
    window.parent.postMessage({ gamebox: 1, ...msg }, this.hostOrigin);
  }

  on(type: HostToGameMessage['type'], fn: (msg: HostToGameMessage) => void): void {
    const list = this.handlers.get(type) ?? [];
    list.push(fn);
    this.handlers.set(type, list);
  }

  /** Сообщать сайту высоту содержимого, чтобы iframe подстраивался без прокрутки. */
  watchHeight(el: HTMLElement): void {
    if (!this.canTalk || typeof ResizeObserver === 'undefined') return;
    this.resizeObserver = new ResizeObserver(() => this.send({ type: 'resize', height: Math.ceil(el.getBoundingClientRect().height) }));
    this.resizeObserver.observe(el);
  }

  /** Ждать ссылку-приглашение от загрузчика (страница сайта знает свой адрес). */
  requestInviteLink(code: string, timeoutMs = 1500): Promise<string | null> {
    if (!this.canTalk) return Promise.resolve(null);
    return new Promise((resolve) => {
      const timer = window.setTimeout(() => resolve(null), timeoutMs);
      this.on('inviteLink', (msg) => {
        if (msg.type === 'inviteLink' && msg.code === code) {
          window.clearTimeout(timer);
          resolve(msg.url);
        }
      });
      this.send({ type: 'invite', code });
    });
  }

  private receive(e: MessageEvent): void {
    if (e.origin !== this.hostOrigin || e.source !== window.parent) return;
    if (!GameBoxMessages.isHostMessage(e.data)) return;
    for (const fn of this.handlers.get(e.data.type) ?? []) fn(e.data);
  }
}
