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

  /**
   * Сохранить соло-прогон под ником: сервер повторяет партию и записывает лучший результат ника.
   * Отправляется с гостевым токеном браузера: ник закрепляется за браузером, который первым записал под ним результат.
   */
  async submit(nick: string, run: SoloRun): Promise<NickScoreResult> {
    const body = {
      nick,
      run: { game: run.game, seed: run.seed, endTick: run.endTick, log: run.log, score: run.score, version: run.version },
    };
    await this.api.ensureGuest();
    try {
      return await this.api.request<NickScoreResult>('POST', '/api/v1/nick-scores', body);
    } catch (err) {
      if ((err as { status?: number }).status !== 401) throw err;
      // сервер не принял токен (например, сменился секрет): продлеваем гостя и отправляем ещё раз
      this.api.player = null;
      await this.api.ensureGuest();
      return this.api.request<NickScoreResult>('POST', '/api/v1/nick-scores', body);
    }
  }

  board(limit = 10): Promise<NickBoard> {
    return this.api.request<NickBoard>('GET', `/api/v1/nick-scores/${encodeURIComponent(this.game)}?limit=${limit | 0}`, undefined, { auth: false });
  }
}
