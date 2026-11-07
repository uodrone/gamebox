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
  score: number;
  round: number;
  reason: string | null;
}

export interface GameBoxApi {
  token: string | null;
  player: GuestPlayer | null;
  wsUrl(ticket: string): string;
  ensureGuest(): Promise<GuestPlayer>;
  createRoom(game: string, mode: string): Promise<RoomTicket>;
  joinRoom(code: string): Promise<RoomTicket>;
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
