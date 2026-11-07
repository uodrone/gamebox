import { describe, it, expect } from 'vitest';
import { readFileSync } from 'node:fs';
import * as C from '../src/config.js';
import { SnowCraftSim } from '../src/sim.js';
import { VectorRecorder } from '../scripts/vector-bot.mjs';

class Duel {
  static create(seed = 1) {
    const g = new SnowCraftSim(seed, { mode: 'duel' });
    g.startRound(1);
    return g;
  }

  static run(g, ticks) {
    for (let i = 0; i < ticks; i++) g.step();
  }
}

describe('дуэль', () => {
  it('у каждой стороны три мальчика, стороны на своих половинах', () => {
    const g = Duel.create(3);
    expect(g.player.length).toBe(C.DUEL_BOYS);
    expect(g.enemies.length).toBe(C.DUEL_BOYS);
    for (const e of g.enemies) {
      expect(e.x).toBeLessThan(SnowCraftSim.diag(e.y));
      expect(g.blockedForBody(e.x, e.y)).toBe(false);
    }
  });

  it('вторая сторона управляется командами и не заходит за диагональ', () => {
    const g = Duel.create(4);
    const e = g.enemies[0];
    expect(g.command({ side: 'e', type: 'grab', index: 0, x: e.x, y: e.y })).toBe(true);
    g.command({ side: 'e', type: 'move', index: 0, x: 5000, y: 300 });
    expect(e.x).toBeLessThanOrEqual(SnowCraftSim.diag(e.y) - 16);
    Duel.run(g, 40);
    expect(e.power).toBe(8);
    g.command({ side: 'e', type: 'release', index: 0 });
    expect(g.balls.some((b) => b.owner === 'e' && b.dx > 0)).toBe(true);
  });

  it('в соло вторая сторона не принимает команды', () => {
    const g = new SnowCraftSim(1);
    g.startRound(1);
    expect(g.command({ side: 'e', type: 'grab', index: 0, x: 100, y: 100 })).toBe(false);
  });

  it('мальчик дуэли выбывает со второго попадания; победа в раунде засчитывается', () => {
    const g = Duel.create(8);
    g.enemies.forEach((e) => { e.state = 'dead'; });
    g.step();
    expect(g.phase).toBe('roundWon');
    expect(g.wins.p).toBe(1);
    expect(g.winner).toBe('p');
    g.advanceRound();
    expect(g.round).toBe(2);
    expect(g.enemies.every((e) => e.state === 'ready')).toBe(true);
    g.enemies.forEach((e) => { e.state = 'dead'; });
    g.step();
    expect(g.phase).toBe('matchOver');
    expect(g.winner).toBe('p');
  });

  it('раунд заканчивается по времени; ничья, если «жизней» поровну', () => {
    const g = Duel.create(9);
    g.roundTicks = C.DUEL_ROUND_MAX_TICKS - 1;
    g.step();
    expect(g.phase).toBe('roundWon');
    expect(g.winner).toBe(null);
    expect(g.wins).toEqual({ p: 0, e: 0 });
  });

  it('очков в дуэли нет', () => {
    const g = Duel.create(2);
    g.player[0].hits = 1;
    g.hitHumanBoy('p', g.player[0]);
    expect(g.player[0].state).toBe('dead');
    expect(g.score).toBe(0);
  });
});

describe('лог ввода и повторный прогон', () => {
  it('ввод из очереди применяется на следующем тике и пишется в лог', () => {
    const g = new SnowCraftSim(5);
    g.startRound(1);
    g.queueInput({ type: 'grab', index: 0, x: 900.4, y: 470.6 });
    expect(g.player[0].state).toBe('ready');
    g.step();
    expect(g.player[0].state).toBe('charging');
    expect(g.log).toEqual([[1, 0, 0, 0, 900, 471]]);
  });

  it('подряд идущие перемещения схлопываются', () => {
    const g = new SnowCraftSim(5);
    g.startRound(1);
    g.queueInput({ type: 'grab', index: 0, x: 900, y: 470 });
    g.step();
    g.queueInput({ type: 'move', index: 0, x: 910, y: 470 });
    g.queueInput({ type: 'move', index: 0, x: 920, y: 480 });
    g.step();
    expect(g.log.length).toBe(2);
    expect(g.log[1]).toEqual([2, 0, 1, 0, 920, 480]);
  });

  it('replay по seed и логу даёт тот же итог, что и живая партия', () => {
    for (const mode of ['solo', 'duel']) {
      const v = VectorRecorder.record({ name: 't', mode, seed: 31, botSeed: 4, ticks: 4000 });
      const r = SnowCraftSim.replay({ seed: v.seed, mode, log: v.log, endTick: v.endTick });
      expect(r.hash).toBe(v.final.hash);
      expect(r.score).toBe(v.final.score);
    }
  });

  it('подделанный лог даёт другой результат', () => {
    const v = VectorRecorder.record({ name: 't', mode: 'solo', seed: 42, botSeed: 7, ticks: 6000 });
    const forged = v.log.map((row) => row.slice());
    for (const row of forged) if (row[2] === 0) row[5] -= 60; // все взятия сдвинуты
    const r = SnowCraftSim.replay({ seed: v.seed, log: forged, endTick: v.endTick });
    expect(r.hash).not.toBe(v.final.hash);
  });

  it('файл общих векторов совпадает с текущей симуляцией (npm run vectors)', () => {
    const file = JSON.parse(readFileSync(new URL('../../../../shared/test-vectors/snowcraft/vectors.json', import.meta.url), 'utf8'));
    for (const v of file.vectors) {
      const r = SnowCraftSim.replay({ seed: v.seed, mode: v.mode, log: v.log, endTick: v.endTick });
      expect({ name: v.name, hash: r.hash }).toEqual({ name: v.name, hash: v.final.hash });
    }
  });

  it('все координаты в состоянии — целые числа', () => {
    const g = new SnowCraftSim(77, { mode: 'duel' });
    g.startRound(1);
    g.queueInput({ side: 'e', type: 'grab', index: 1, x: 174.7, y: 100.2 });
    for (let i = 0; i < 600; i++) g.step();
    for (const b of [...g.player, ...g.enemies, ...g.balls]) {
      expect(Number.isInteger(b.x) && Number.isInteger(b.y)).toBe(true);
    }
  });
});
