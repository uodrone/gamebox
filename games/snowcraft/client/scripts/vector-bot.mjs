// Скриптовый «игрок» для тестовых векторов: детерминированно генерирует ввод по своему seed.
import { Rng } from '../src/rng.js';
import { SnowCraftSim } from '../src/sim.js';

export class VectorBot {
  /** @param {SnowCraftSim} sim @param {'p'|'e'} side @param {number} seed */
  constructor(sim, side, seed) {
    this.sim = sim;
    this.side = side;
    this.rng = new Rng(seed);
    this.holding = -1;
    this.releaseAt = 0;
  }

  /** Решение бота на текущем тике (до sim.step()). */
  act() {
    const sim = this.sim;
    if (sim.phase !== 'playing') return;
    const boys = sim.boysOf(this.side);
    if (this.holding >= 0) {
      const b = boys[this.holding];
      if (!b || b.state !== 'charging') { this.holding = -1; return; }
      if (sim.tick >= this.releaseAt) {
        sim.queueInput({ side: this.side, type: 'release', index: this.holding });
        this.holding = -1;
      } else if (this.rng.int(1, 4) === 1) {
        sim.queueInput({ side: this.side, type: 'move', index: this.holding, x: b.x + this.rng.int(-30, 30), y: b.y + this.rng.int(-20, 20) });
      }
      return;
    }
    if (this.rng.int(1, 12) !== 1) return;
    const i = this.rng.int(0, boys.length - 1);
    const b = boys[i];
    if (!b || b.state !== 'ready') return;
    sim.queueInput({ side: this.side, type: 'grab', index: i, x: b.x, y: b.y });
    this.holding = i;
    this.releaseAt = sim.tick + this.rng.int(10, 45);
  }
}

export class VectorRecorder {
  /** Прогон партии ботами; возвращает вектор: seed, лог, контрольные хеши. */
  static record({ name, mode, seed, botSeed, ticks, every = 60, passive = false }) {
    const sim = new SnowCraftSim(seed, { mode });
    sim.startRound(1);
    const bots = passive ? [] : [new VectorBot(sim, 'p', botSeed)];
    if (mode === 'duel') bots.push(new VectorBot(sim, 'e', botSeed ^ 0x5bd1e995));
    const checkpoints = [];
    while (sim.tick < ticks) {
      if (sim.phase === 'roundWon') { sim.advanceRound(); continue; }
      if (sim.phase !== 'playing') break;
      for (const b of bots) b.act();
      sim.step();
      sim.events.length = 0;
      if (sim.tick % every === 0) checkpoints.push([sim.tick, sim.stateHash()]);
    }
    return {
      name, mode, seed, endTick: sim.tick, log: sim.log,
      checkpoints,
      final: { tick: sim.tick, hash: sim.stateHash(), score: sim.score, round: sim.round, phase: sim.phase, wins: sim.wins },
    };
  }
}
