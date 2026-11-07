// Разбор снапшотов дуэли протокола v2. Снапшот — позиционный массив:
// [tick, phase, round, roundTicks, winsP, winsE, winner, player[], enemies[], balls[], obstacles | null, events[]].
// Препятствия приходят только в ключевых снапшотах (новый раунд, подключение), поэтому декодер помнит последние.
import { NetProtocol } from './net-protocol.js';

export class SnapshotDecoder {
  static FIELDS = 12;

  constructor() {
    this.obstacles = [];
  }

  /** Снапшот сервера → объект с полями, привычными рендеру (player, enemies, balls, obstacles). */
  decode(d) {
    if (!Array.isArray(d) || d.length !== SnapshotDecoder.FIELDS) throw new Error('Неверный формат снапшота');
    const [tick, phase, round, roundTicks, winsP, winsE, winner, player, enemies, balls, obstacles, events] = d;
    if (obstacles) {
      this.obstacles = obstacles.map((row) => ({ kind: NetProtocol.OBSTACLE_KINDS[row[0]], x: row[1], y: row[2], rx: row[3], ry: row[4] }));
    }
    return {
      tick,
      phase: NetProtocol.PHASE_NAMES[phase] || 'idle',
      round,
      roundTicks,
      wins: { p: winsP, e: winsE },
      winner: winner >= 0 ? NetProtocol.SIDES[winner] : null,
      player: player.map((row, i) => NetProtocol.boyFromRow(row, i)),
      enemies: enemies.map((row, i) => NetProtocol.boyFromRow(row, i)),
      balls: balls.map((row) => ({ id: row[0], owner: NetProtocol.SIDES[row[1]], x: row[2], y: row[3] })),
      obstacles: this.obstacles,
      events: (events || []).map((row) => NetProtocol.decodeEvent(row, tick)),
    };
  }
}
