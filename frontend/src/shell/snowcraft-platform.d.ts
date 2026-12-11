// Типы глобального объекта сборки snowcraft-platform.js (games/snowcraft/client, src/net/platform-entry.js).

export interface GameInstance {
  destroy(): void;
}

export interface SoloRun {
  game: string;
  mode: 'solo';
  version: number;
  seed: number;
  endTick: number;
  score: number;
  round: number;
  phase: string;
  log: number[][];
}

export interface GameEvent {
  type: string;
  [key: string]: unknown;
}

export interface GuestPlayer {
  token: string;
  playerId: string;
  nick: string;
  expiresAt: string;
  isGuest?: boolean;
}

export interface LeaderboardRow {
  rank: number;
  nick: string;
  value: number;
  achievedAt: string;
  isMe: boolean;
}

export interface LeaderboardResponse {
  game: string;
  mode: string;
  season: string;
  total: number;
  top: LeaderboardRow[];
  me: LeaderboardRow | null;
}

export interface RoomTicket {
  code: string;
  ticket: string;
  seat: number;
  expiresAt: string;
}

export interface QuickMatchResponse {
  status: 'matched' | 'timeout' | 'cancelled';
  code: string | null;
  ticket: string | null;
  seat: number;
}

export interface SoloResultResponse {
  accepted: boolean;
  stored: boolean;
  improved: boolean;
  score: number;
  round: number;
  best: number | null;
  rank: number | null;
  reason: string | null;
}

export interface GameBoxApi {
  baseUrl: string;
  token: string | null;
  player: GuestPlayer | null;
  /** Ник для следующей гостевой сессии (null — сервер придумает). */
  nick: string | null;
  /** Запрос к API: разбор ProblemDetails в GameBoxApiError; auth=false — без токена игрока. */
  request<T>(method: string, path: string, body?: unknown, options?: { signal?: AbortSignal; auth?: boolean }): Promise<T>;
  wsUrl(ticket: string): string;
  readonly isGuest: boolean;
  ensureGuest(): Promise<GuestPlayer>;
  authMethods(): Promise<{ guest: boolean; devAccount: boolean; identity?: string | null; clientId?: string | null }>;
  auth: { ensure(): Promise<GuestPlayer> } | null;
  devLogin(nick: string): Promise<GuestPlayer>;
  leaderboard(game: string, mode: string, limit?: number): Promise<LeaderboardResponse>;
  createRoom(game: string, mode: string): Promise<RoomTicket>;
  joinRoom(code: string, nick?: string): Promise<RoomTicket>;
  quickMatch(game: string, mode: string, signal?: AbortSignal): Promise<QuickMatchResponse>;
  cancelQuickMatch(): Promise<unknown>;
  submitSolo(run: SoloRun): Promise<SoloResultResponse>;
}

export interface GameBoxApiErrorLike extends Error {
  status: number;
  code: string;
}

export interface SnowCraftPlatformGlobal {
  version: string;
  GameBoxApi: new (options?: { baseUrl?: string; token?: string | null; nick?: string | null }) => GameBoxApi;
  NetProtocol: { errorText(code: string): string };
  mountSolo(element: HTMLElement, options?: { sound?: boolean; onEvent?: (e: GameEvent) => void }): GameInstance;
  mountDuel(
    element: HTMLElement,
    options: { wsUrl: string; graceSeconds?: number; autoReady?: boolean; sound?: boolean; onEvent?: (e: GameEvent) => void },
  ): GameInstance;
}

declare global {
  interface Window {
    SnowCraftPlatform?: SnowCraftPlatformGlobal;
  }
}
