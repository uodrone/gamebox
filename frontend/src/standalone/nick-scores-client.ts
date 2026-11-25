// Рекорды по нику (отдельная версия игры без аккаунтов): запросы идут через общий API-клиент игры.
import type { GameBoxApi, SoloRun } from '../shell/snowcraft-platform';

export interface NickScoreResult {
  accepted: boolean;
  stored: boolean;
  improved: boolean;
  nick: string;
  score: number;
  round: number;
  best: number | null;
  rank: number | null;
  reason: string | null;
}

export interface NickBoardRow {
  rank: number;
  nick: string;
  value: number;
  round: number;
  achievedAt: string;
}

export interface NickBoard {
  game: string;
  season: string;
  top: NickBoardRow[];
  total: number;
}

export class NickScoresClient {
  constructor(
    private readonly api: GameBoxApi,
    private readonly game: string,
  ) {}

  /** Сохранить соло-прогон под ником: сервер повторяет партию и записывает лучший результат ника. */
  submit(nick: string, run: SoloRun): Promise<NickScoreResult> {
    const body = {
      nick,
      run: { game: run.game, seed: run.seed, endTick: run.endTick, log: run.log, score: run.score, version: run.version },
    };
    return this.api.request<NickScoreResult>('POST', '/api/v1/nick-scores', body, { auth: false });
  }

  board(limit = 10): Promise<NickBoard> {
    return this.api.request<NickBoard>('GET', `/api/v1/nick-scores/${encodeURIComponent(this.game)}?limit=${limit | 0}`, undefined, { auth: false });
  }
}
