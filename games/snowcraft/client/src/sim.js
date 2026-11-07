// Игровая логика SnowCraft. Не зависит от DOM, времени и системной случайности.
// Все величины целые: симуляция детерминирована и переносится на C# (эталон: server/src/GameBox.Games.SnowCraft).
//
// Режимы:
//   solo — игрок (сторона 'p') против компьютера (сторона 'e'), раунды 1..FINAL_ROUND, очки;
//   duel — два человека, симметричная дуэль 3 на 3, серия до DUEL_WINS_TO_MATCH побед.
//
// Ввод: queueInput() кладёт команду в очередь, step() применяет её в начале следующего тика
// и записывает в лог [тик, сторона, тип, индекс, x, y]. По seed и логу партия воспроизводится (replay).

import * as C from './config.js';
import { Rng } from './rng.js';

const ENEMY_HITTABLE = new Set(['ready', 'walk', 'windup', 'cock', 'toss', 'recover']);
const PHASE_CODE = { idle: 0, playing: 1, roundWon: 2, lost: 3, won: 4, matchOver: 5 };
const STATE_CODE = {
  ready: 1, charging: 2, throw: 3, dazed: 4, dead: 5,
  walk: 6, windup: 7, cock: 8, toss: 9, ow: 10, down: 11, recover: 12,
};
const SIDE_CODE = { p: 0, e: 1 };
const SIDE_BY_CODE = ['p', 'e'];
const CMD_CODE = { grab: 0, move: 1, release: 2, cancel: 3 };
const CMD_BY_CODE = ['grab', 'move', 'release', 'cancel'];

export class SnowCraftSim {
  /**
   * @param {number} seed
   * @param {{ mode?: 'solo' | 'duel' }} [options]
   */
  constructor(seed = 1, options = {}) {
    this.mode = options.mode === 'duel' ? 'duel' : 'solo';
    this.seed = seed >>> 0;
    this.rng = new Rng(seed);
    this.tick = 0;
    this.round = 0;
    this.roundTicks = 0;
    this.score = 0;
    this.phase = 'idle'; // idle | playing | roundWon | lost | won | matchOver
    this.wins = { p: 0, e: 0 };
    this.winner = null; // победитель последнего раунда или матча в дуэли: 'p' | 'e' | null (ничья)
    this.player = [];
    this.enemies = [];
    this.balls = [];
    this.obstacles = [];
    this.nextId = 1;
    this.events = [];
    this.pending = [];
    this.log = [];
  }

  /* ---------- статические помощники ---------- */

  /** Граница сторон: сторона 'e' слева-сверху (x <= diag(y)), сторона 'p' справа-снизу. */
  static diag(y) {
    return 2 * (C.STAGE_H - y);
  }

  static enemiesForRound(round) {
    return C.ENEMY_BASE + round;
  }

  static clamp(v, a, b) {
    return v < a ? a : v > b ? b : v;
  }

  /** Точка внутри эллипса препятствия (с запасом pad). Только целые числа: без деления. */
  static insideObstacle(o, x, y, padX = 0, padY = 0) {
    const ax = o.rx + padX;
    const ay = o.ry + padY;
    const dx = x - o.x;
    const dy = y - o.y;
    return dx * dx * ay * ay + dy * dy * ax * ax < ax * ax * ay * ay;
  }

  /** Команда → компактная запись лога [тик, сторона, тип, индекс, x, y]. */
  static encodeInput(tick, cmd) {
    return [tick, SIDE_CODE[cmd.side || 'p'], CMD_CODE[cmd.type], cmd.index | 0, cmd.x | 0, cmd.y | 0];
  }

  static decodeInput(row) {
    return { side: SIDE_BY_CODE[row[1]], type: CMD_BY_CODE[row[2]], index: row[3], x: row[4], y: row[5] };
  }

  /**
   * Повторный прогон партии по seed и логу ввода (серверная проверка результата соло).
   * @param {{ seed: number, mode?: 'solo'|'duel', log: number[][], endTick: number }} run
   */
  static replay(run) {
    const g = new SnowCraftSim(run.seed, { mode: run.mode || 'solo' });
    g.startRound(1);
    const log = run.log || [];
    let i = 0;
    while (g.tick < run.endTick) {
      if (g.phase === 'roundWon') { g.advanceRound(); continue; }
      if (g.phase !== 'playing') break;
      while (i < log.length && log[i][0] === g.tick + 1) g.pending.push(SnowCraftSim.decodeInput(log[i++]));
      g.step();
      g.events.length = 0;
    }
    return { score: g.score, round: g.round, phase: g.phase, tick: g.tick, hash: g.stateHash(), wins: { ...g.wins } };
  }

  /* ---------- события ---------- */

  consumeEvents() {
    const ev = this.events;
    this.events = [];
    return ev;
  }

  /* ---------- препятствия ---------- */

  /** Занята ли точка для тела мальчика. */
  blockedForBody(x, y) {
    for (const o of this.obstacles) {
      if (SnowCraftSim.insideObstacle(o, x, y, C.BODY_PAD_X, C.BODY_PAD_Y)) return true;
    }
    return false;
  }

  buildObstacles() {
    const list = [];
    for (const f of C.FORTS) list.push({ kind: 'fort', x: f.x, y: f.y, rx: C.FORT_RX, ry: C.FORT_RY });
    for (const t of C.BIG_TREES) list.push({ kind: 'bigTree', x: t.x, y: t.y, rx: C.BIG_TREE_RX, ry: C.BIG_TREE_RY });
    // небольшие ёлки: по две на каждую сторону, подальше от границы, крепостей и стартовых позиций
    const starts = this.mode === 'duel' ? C.PLAYER_START.concat(C.DUEL_E_START) : C.PLAYER_START;
    for (let i = 0; i < C.TREES_PER_ROUND; i++) {
      const computerSide = i % 2 === 0;
      let best = null;
      for (let attempt = 0; attempt < 80; attempt++) {
        const y = this.rng.int(140, C.STAGE_H - 90);
        const x = this.rng.int(140, C.STAGE_W - 140);
        const d = SnowCraftSim.diag(y);
        if (computerSide ? x > d - 110 : x < d + 110) continue;
        let ok = true;
        for (const o of list) {
          if (Math.abs(o.x - x) < 130 && Math.abs(o.y - y) < 70) { ok = false; break; }
        }
        for (const p of starts) {
          if (Math.abs(p.x - x) < 110 && Math.abs(p.y - y) < 90) { ok = false; break; }
        }
        if (ok) { best = { x, y }; break; }
      }
      if (best) list.push({ kind: 'tree', x: best.x, y: best.y, rx: C.TREE_RX, ry: C.TREE_RY });
    }
    return list;
  }

  /* ---------- раунд ---------- */

  static humanBoy(i, p) {
    return { id: i, x: p.x, y: p.y, state: 'ready', hits: 0, power: 0, chargeTicks: 0, steps: 0 };
  }

  startRound(round) {
    this.round = round;
    this.roundTicks = 0;
    this.phase = 'playing';
    this.balls = [];
    this.pending = [];
    this.obstacles = this.buildObstacles();
    this.player = C.PLAYER_START.map((p, i) => SnowCraftSim.humanBoy(i, p));
    if (this.mode === 'duel') {
      this.enemies = C.DUEL_E_START.map((p, i) => ({ ...SnowCraftSim.humanBoy(i, p), dx: 0, dy: 0, wait: 0 }));
      this.events.push({ type: 'roundStart', round, enemies: this.enemies.length });
      return;
    }
    const n = SnowCraftSim.enemiesForRound(round);
    const enemies = [];
    for (let i = 0; i < n; i++) {
      let x = 0, y = 0;
      for (let attempt = 0; attempt < 24; attempt++) {
        y = this.rng.int(C.SPAWN_Y_MIN, C.SPAWN_Y_MAX);
        x = this.rng.int(C.EDGE_MARGIN, Math.max(C.EDGE_MARGIN, SnowCraftSim.diag(y) - 48));
        let free = !this.blockedForBody(x, y);
        for (const o of enemies) {
          if (free && Math.abs(o.x - x) < 44 && Math.abs(o.y - y) < 30) free = false;
        }
        if (free) break;
      }
      enemies.push({
        id: i, x, y, state: 'ready', hits: 0, steps: 0, dx: 0, dy: 0,
        wait: this.rng.int(0, 50),
      });
    }
    this.enemies = enemies;
    this.events.push({ type: 'roundStart', round, enemies: n });
  }

  advanceRound() {
    if (this.phase === 'roundWon') this.startRound(this.round + 1);
  }

  /** Применить изменение счёта: счёт не опускается ниже нуля после каждого события. */
  applyScore(delta, x = 0, y = 0) {
    this.score = Math.max(0, this.score + delta);
    this.events.push({ type: 'score', delta, score: this.score, x, y });
  }

  remainingEnemies() {
    let n = 0;
    for (const e of this.enemies) if (e.state !== 'dead') n++;
    return n;
  }

  countBalls(owner) {
    let n = 0;
    for (const b of this.balls) if (b.owner === owner) n++;
    return n;
  }

  spawnBall(owner, boy, power) {
    const dir = owner === 'p' ? -1 : 1;
    this.balls.push({
      id: this.nextId++, owner,
      x: boy.x, y: boy.y - C.HAND_HEIGHT,
      dx: dir * C.SNOWBALL_SPEED_X, dy: dir * C.SNOWBALL_SPEED_Y,
      power, range: power * C.RANGE_PER_POWER, steps: 0,
    });
    this.events.push({ type: 'throw', owner, power, x: boy.x, y: boy.y });
  }

  /** Перемещение управляемого мальчика: в границах своей стороны и не в препятствие. */
  moveBoy(side, boy, x, y) {
    x = Math.round(x);
    y = Math.round(y);
    if (side === 'p') {
      y = SnowCraftSim.clamp(y, C.PLAYER_Y_MIN, C.PLAYER_Y_MAX);
      x = SnowCraftSim.clamp(x, SnowCraftSim.diag(y) + 16, C.STAGE_W - 20);
    } else {
      y = SnowCraftSim.clamp(y, C.PLAYER_Y_MIN, C.DUEL_E_Y_MAX);
      x = SnowCraftSim.clamp(x, C.DUEL_E_X_MIN, SnowCraftSim.diag(y) - 16);
    }
    if (this.blockedForBody(x, y)) return false;
    boy.x = x;
    boy.y = y;
    return true;
  }

  /** Сторона, которой управляет человек: в соло только 'p', в дуэли обе. */
  isHumanSide(side) {
    return side === 'p' || (side === 'e' && this.mode === 'duel');
  }

  boysOf(side) {
    return side === 'p' ? this.player : this.enemies;
  }

  /** Индекс готового мальчика стороны side под точкой (x, y) в координатах сцены, либо -1. */
  pickBoy(x, y, side = 'p') {
    let best = -1, bestD = Infinity;
    this.boysOf(side).forEach((b, i) => {
      if (b.state !== 'ready') return;
      if (Math.abs(x - b.x) > 24 || y < b.y - 56 || y > b.y + 10) return;
      const d = Math.abs(x - b.x) + Math.abs(y - (b.y - 22));
      if (d < bestD) { bestD = d; best = i; }
    });
    return best;
  }

  /** Совместимость со старым API соло. */
  pickPlayerBoy(x, y) {
    return this.pickBoy(x, y, 'p');
  }

  /**
   * Немедленное применение команды. grab (взять и начать набирать силу), move, release (бросок), cancel.
   * @param {{ type: string, index: number, x?: number, y?: number, side?: 'p'|'e' }} cmd
   */
  command(cmd) {
    if (this.phase !== 'playing') return false;
    const side = cmd.side || 'p';
    if (!this.isHumanSide(side)) return false;
    const boy = this.boysOf(side)[cmd.index];
    if (!boy) return false;
    switch (cmd.type) {
      case 'grab':
        if (boy.state !== 'ready') return false;
        boy.state = 'charging';
        boy.power = 0;
        boy.chargeTicks = 0;
        this.moveBoy(side, boy, cmd.x, cmd.y);
        return true;
      case 'move':
        if (boy.state !== 'charging') return false;
        this.moveBoy(side, boy, cmd.x, cmd.y);
        return true;
      case 'release':
        if (boy.state !== 'charging') return false;
        if (this.countBalls(side) < C.MAX_SNOWBALLS) this.spawnBall(side, boy, boy.power);
        boy.state = 'throw';
        boy.steps = C.PLAYER_THROW_STEPS;
        boy.power = 0;
        return true;
      case 'cancel':
        if (boy.state !== 'charging') return false;
        boy.state = 'ready';
        boy.power = 0;
        return true;
      default:
        return false;
    }
  }

  /**
   * Поставить команду в очередь: она применится в начале следующего тика и попадёт в лог.
   * Подряд идущие перемещения одного мальчика схлопываются (в лог идёт только последнее).
   */
  queueInput(cmd) {
    const c = {
      side: cmd.side || 'p', type: cmd.type, index: cmd.index | 0,
      x: Math.round(cmd.x || 0), y: Math.round(cmd.y || 0),
    };
    const last = this.pending[this.pending.length - 1];
    if (c.type === 'move' && last && last.type === 'move' && last.side === c.side && last.index === c.index) {
      this.pending[this.pending.length - 1] = c;
    } else {
      this.pending.push(c);
    }
  }

  applyPending() {
    if (!this.pending.length) return;
    const list = this.pending;
    this.pending = [];
    for (const cmd of list) {
      if (this.command(cmd)) this.log.push(SnowCraftSim.encodeInput(this.tick, cmd));
    }
  }

  /* ---------- попадания ---------- */

  hitComputerBoy(e) {
    e.hits++;
    this.events.push({ type: 'hit', side: 'e', id: e.id, hits: e.hits, x: e.x, y: e.y });
    if (e.hits >= C.ENEMY_HITS_TO_FALL) {
      e.state = 'dead';
      this.events.push({ type: 'down', side: 'e', id: e.id, x: e.x, y: e.y });
      this.applyScore(C.SCORE_ENEMY_DOWN, e.x, e.y - C.BOY_H);
    } else if (e.hits === 1) {
      e.state = 'ow';
      e.steps = C.ENEMY_OW_STEPS;
    } else {
      e.state = 'down';
      e.steps = C.ENEMY_DOWN_STEPS;
    }
  }

  /** Попадание в мальчика человека (сторона 'p' в соло, любая сторона в дуэли). */
  hitHumanBoy(side, p) {
    p.hits++;
    this.events.push({ type: 'hit', side, id: p.id, hits: p.hits, x: p.x, y: p.y });
    p.power = 0;
    if (p.hits >= C.PLAYER_HITS_TO_FALL) {
      p.state = 'dead';
      this.events.push({ type: 'down', side, id: p.id, x: p.x, y: p.y });
      if (this.mode === 'solo') this.applyScore(C.SCORE_PLAYER_DOWN, p.x, p.y - C.BOY_H);
    } else {
      p.state = 'dazed';
      p.steps = C.PLAYER_DAZE_STEPS;
    }
  }

  static overlaps(ball, boy) {
    return (
      Math.abs(ball.x - boy.x) <= C.BOY_HALF_W + C.BALL_HALF &&
      ball.y >= boy.y - C.BOY_H - C.BALL_HALF &&
      ball.y <= boy.y + C.BALL_HALF
    );
  }

  /** Столкновение снежка с препятствием или мальчиком. true — снежок погас. */
  collideBall(b) {
    const gy = b.y + C.HAND_HEIGHT; // положение снежка на земле
    for (const o of this.obstacles) {
      if (SnowCraftSim.insideObstacle(o, b.x, gy)) {
        this.events.push({ type: 'blocked', kind: o.kind, x: b.x, y: b.y });
        return true;
      }
    }
    if (b.owner === 'p') {
      for (const e of this.enemies) {
        if (this.mode === 'duel') {
          if (e.state !== 'dead' && SnowCraftSim.overlaps(b, e)) { this.hitHumanBoy('e', e); return true; }
        } else if (ENEMY_HITTABLE.has(e.state) && SnowCraftSim.overlaps(b, e)) {
          this.hitComputerBoy(e);
          return true;
        }
      }
    } else {
      for (const p of this.player) {
        if (p.state !== 'dead' && SnowCraftSim.overlaps(b, p)) { this.hitHumanBoy('p', p); return true; }
      }
    }
    return false;
  }

  stepBalls() {
    const alive = [];
    for (const b of this.balls) {
      if (b.steps >= b.range) {
        this.events.push({ type: 'splat', x: b.x, y: b.y });
        continue;
      }
      // Шаг снежка проверяется в два приёма, чтобы быстрый снежок не пролетал сквозь цель.
      let consumed = false;
      for (let k = 0; k < 2 && !consumed; k++) {
        b.x += b.dx / 2;
        b.y += b.dy / 2;
        consumed = this.collideBall(b);
      }
      b.steps++;
      if (consumed) this.events.push({ type: 'splat', x: b.x, y: b.y });
      else alive.push(b);
    }
    this.balls = alive;
  }

  /* ---------- компьютерные мальчики ---------- */

  enemyWalk(e) {
    const nx = e.x + e.dx, ny = e.y + e.dy;
    if (this.blockedForBody(nx, ny)) { // препятствие: останавливается
      e.state = 'ready';
      return;
    }
    e.x = nx;
    e.y = ny;
    if (e.x < C.EDGE_MARGIN) { e.dx = C.EDGE_TURN_X[0]; e.dy = C.EDGE_TURN_X[1]; }
    else if (e.y < C.EDGE_MARGIN) { e.dx = C.EDGE_TURN_Y[0]; e.dy = C.EDGE_TURN_Y[1]; }
    if (e.x > SnowCraftSim.diag(e.y)) {
      e.x = SnowCraftSim.diag(e.y); // за диагональ не заходит: останавливается и готовится бросать
      e.state = 'windup';
      e.steps = C.ENEMY_WINDUP_STEPS;
      return;
    }
    e.steps--;
    if (e.steps <= 0) e.state = 'ready';
  }

  enemyStep(e) {
    switch (e.state) {
      case 'ready': {
        if (e.wait > 0) { e.wait--; return; }
        const r = this.rng.int(1, 10);
        if (r === 1) {
          const s = this.rng.int(0, 1) ? 1 : -1;
          e.dx = C.WALK_A[0] * s; e.dy = C.WALK_A[1] * s;
          e.steps = this.rng.int(1, 99);
          e.state = 'walk';
        } else if (r === 2) {
          const s = this.rng.int(0, 1) ? 1 : -1;
          e.dx = C.WALK_B[0] * s; e.dy = C.WALK_B[1] * s;
          e.steps = 5;
          e.state = 'walk';
        } else if (r === 3 || r === 4) {
          e.state = 'windup';
          e.steps = C.ENEMY_WINDUP_STEPS;
        }
        return;
      }
      case 'walk':
        this.enemyWalk(e);
        return;
      case 'windup':
        if (--e.steps <= 0) {
          e.state = 'cock';
          e.steps = this.rng.int(6, 15);
        }
        return;
      case 'cock':
        if (--e.steps <= 0) {
          if (this.countBalls('e') < C.MAX_SNOWBALLS) {
            this.spawnBall('e', e, this.rng.int(5, 8));
            e.state = 'toss';
            e.steps = C.ENEMY_TOSS_STEPS;
          } else {
            e.steps = 1; // нет свободного места для снежка: повторить на следующем шаге
          }
        }
        return;
      case 'toss':
        if (--e.steps <= 0) e.state = 'ready';
        return;
      case 'ow':
        if (--e.steps <= 0) { e.state = 'recover'; e.steps = C.ENEMY_RECOVER_STEPS; }
        return;
      case 'down':
        if (--e.steps <= 0) { e.state = 'ow'; e.steps = C.ENEMY_GETUP_OW_STEPS; }
        return;
      case 'recover':
        if (--e.steps <= 0) e.state = 'ready';
        return;
      default:
    }
  }

  static humanStep(p) {
    if (p.state === 'dazed' || p.state === 'throw') {
      if (--p.steps <= 0) p.state = 'ready';
    }
  }

  stepBoys() {
    for (const p of this.player) SnowCraftSim.humanStep(p);
    if (this.mode === 'duel') {
      for (const e of this.enemies) SnowCraftSim.humanStep(e);
    } else {
      for (const e of this.enemies) this.enemyStep(e);
    }
  }

  /* ---------- окончание раунда ---------- */

  checkEndSolo() {
    if (this.player.every((p) => p.state === 'dead')) {
      this.phase = 'lost';
      this.balls = [];
      this.events.push({ type: 'lost', round: this.round, score: this.score });
    } else if (this.enemies.every((e) => e.state === 'dead')) {
      this.balls = [];
      if (this.round >= C.FINAL_ROUND) {
        this.phase = 'won';
        this.events.push({ type: 'won', round: this.round, score: this.score });
      } else {
        this.phase = 'roundWon';
        this.events.push({ type: 'roundWon', round: this.round, next: SnowCraftSim.enemiesForRound(this.round + 1) });
      }
    }
  }

  /** Сумма оставшихся «жизней» стороны — для решения раунда по времени. */
  static healthOf(boys) {
    let h = 0;
    for (const b of boys) if (b.state !== 'dead') h += C.PLAYER_HITS_TO_FALL - b.hits;
    return h;
  }

  checkEndDuel() {
    const pDead = this.player.every((p) => p.state === 'dead');
    const eDead = this.enemies.every((e) => e.state === 'dead');
    const timeout = this.roundTicks >= C.DUEL_ROUND_MAX_TICKS;
    if (!pDead && !eDead && !timeout) return;
    let winner = null;
    if (pDead && !eDead) winner = 'e';
    else if (eDead && !pDead) winner = 'p';
    else if (!pDead && !eDead) {
      const hp = SnowCraftSim.healthOf(this.player);
      const he = SnowCraftSim.healthOf(this.enemies);
      winner = hp > he ? 'p' : he > hp ? 'e' : null;
    }
    this.balls = [];
    this.winner = winner;
    if (winner) this.wins[winner]++;
    const matchWinner = this.wins.p >= C.DUEL_WINS_TO_MATCH ? 'p' : this.wins.e >= C.DUEL_WINS_TO_MATCH ? 'e' : null;
    if (matchWinner || this.round >= C.DUEL_MAX_ROUNDS) {
      this.phase = 'matchOver';
      this.winner = matchWinner || (this.wins.p > this.wins.e ? 'p' : this.wins.e > this.wins.p ? 'e' : null);
      this.events.push({ type: 'matchOver', winner: this.winner, wins: { ...this.wins } });
    } else {
      this.phase = 'roundWon';
      this.events.push({ type: 'roundEnd', round: this.round, winner, wins: { ...this.wins } });
    }
  }

  /** Один тик симуляции (1/60 с). */
  step() {
    if (this.phase !== 'playing') return;
    this.tick++;
    this.roundTicks++;
    this.applyPending();
    for (const side of ['p', 'e']) {
      for (const p of this.boysOf(side)) {
        if (p.state === 'charging') {
          p.chargeTicks++;
          if (p.chargeTicks % C.CHARGE_TICKS === 0 && p.power < C.MAX_POWER) p.power++;
        }
      }
    }
    if (this.tick % C.SNOWBALL_TICKS === 0) this.stepBalls();
    if (this.tick % C.BEHAVIOR_TICKS === 0) this.stepBoys();
    if (this.mode === 'duel') this.checkEndDuel();
    else this.checkEndSolo();
  }

  /** Хеш состояния (FNV-1a) — для тестов детерминизма и сверки с C#. */
  stateHash() {
    let h = 0x811c9dc5;
    const mix = (v) => {
      h ^= v | 0;
      h = Math.imul(h, 0x01000193) >>> 0;
    };
    mix(this.tick); mix(this.round); mix(this.score); mix(this.rng.s); mix(PHASE_CODE[this.phase]);
    for (const o of this.obstacles) { mix(o.x); mix(o.y); }
    for (const p of this.player) { mix(p.x); mix(p.y); mix(STATE_CODE[p.state]); mix(p.hits); mix(p.power); mix(p.steps); }
    for (const e of this.enemies) { mix(e.x); mix(e.y); mix(STATE_CODE[e.state]); mix(e.hits); mix(e.steps); mix(e.wait); mix(e.dx); mix(e.dy); }
    for (const b of this.balls) { mix(b.x); mix(b.y); mix(b.steps); mix(b.range); }
    if (this.mode === 'duel') {
      mix(this.wins.p); mix(this.wins.e); mix(this.roundTicks);
      for (const e of this.enemies) mix(e.power);
    }
    return h >>> 0;
  }
}
