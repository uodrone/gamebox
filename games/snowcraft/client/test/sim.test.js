import { describe, it, expect } from 'vitest';
import * as C from '../src/config.js';
import { SnowCraftSim } from '../src/sim.js';

function newRound(seed = 1, round = 1) {
  const g = new SnowCraftSim(seed);
  g.startRound(round);
  return g;
}
function run(g, ticks) { for (let i = 0; i < ticks; i++) g.step(); }

/** Неподвижные соперники (не действуют: wait очень большой). */
function setEnemies(g, list) {
  g.enemies = list.map((e, i) => ({
    id: i, x: e.x, y: e.y, state: e.state || 'ready', hits: 0, steps: e.steps || 100, dx: 0, dy: 0, wait: 99999,
  }));
}
/** Запасной соперник где-то далеко, чтобы раунд не заканчивался. */
const FAR = { x: 100, y: 120, state: 'ow', steps: 999999 };

/** Бросок игрока: взять мальчика, набрать силу power, отпустить. */
function throwFrom(g, idx, x, y, power) {
  g.command({ type: 'grab', index: idx, x, y });
  run(g, power * C.CHARGE_TICKS);
  g.command({ type: 'release', index: idx });
}
/** Высота y мальчика игрока, при которой снежок пройдёт через середину цели (ex, ey). */
const aim = (x0, ex, ey) => ey - C.BOY_H / 2 + C.HAND_HEIGHT + (x0 - ex) / 2;
// Выстрел с (880, 543) в соперника (400, 300): расстояние 480 px, сила 8 (дальность 640 px).
const SHOT = { x: 880, y: aim(880, 400, 300), power: 8 };

describe('раунды и поле', () => {
  it('в раунде N у компьютера 2 + N мальчиков, у игрока всегда три', () => {
    for (const r of [1, 2, 7, 20]) {
      const g = newRound(5, r);
      expect(g.enemies.length).toBe(2 + r);
      expect(SnowCraftSim.enemiesForRound(r)).toBe(2 + r);
      expect(g.player.length).toBe(3);
      expect(g.player.every((p) => p.state === 'ready' && p.hits === 0)).toBe(true);
      expect(g.balls.length).toBe(0);
    }
  });
  it('мальчики компьютера стоят на своей стороне диагонали и не внутри препятствий', () => {
    const g = newRound(9, 20);
    for (const e of g.enemies) {
      expect(e.x).toBeLessThanOrEqual(SnowCraftSim.diag(e.y));
      expect(e.x).toBeGreaterThanOrEqual(C.EDGE_MARGIN);
      expect(g.blockedForBody(e.x, e.y)).toBe(false);
    }
  });
  it('на поле две крепости, две большие ёлки и случайные небольшие ёлки', () => {
    const g = newRound(3, 1);
    const kinds = (k) => g.obstacles.filter((o) => o.kind === k);
    expect(kinds('fort').length).toBe(2);
    expect(kinds('bigTree').length).toBe(2);
    expect(kinds('tree').length).toBeGreaterThanOrEqual(2);
    // крепости по одной на каждую сторону
    const [f1, f2] = kinds('fort');
    expect(f1.x).toBeLessThanOrEqual(SnowCraftSim.diag(f1.y));
    expect(f2.x).toBeGreaterThanOrEqual(SnowCraftSim.diag(f2.y));
  });
  it('небольшие ёлки зависят от seed и не лежат на стартовых позициях игрока', () => {
    const a = newRound(1).obstacles.filter((o) => o.kind === 'tree').map((o) => `${o.x},${o.y}`).join('|');
    const b = newRound(2).obstacles.filter((o) => o.kind === 'tree').map((o) => `${o.x},${o.y}`).join('|');
    expect(a).not.toBe(b);
    for (let s = 1; s <= 20; s++) {
      const g = newRound(s);
      for (const p of g.player) expect(g.blockedForBody(p.x, p.y)).toBe(false);
    }
  });
  it('победа в раунде 20 означает победу в игре, в раунде 19 — переход дальше', () => {
    const g = newRound(1, 19);
    g.enemies.forEach((e) => { e.state = 'dead'; });
    g.step();
    expect(g.phase).toBe('roundWon');
    g.advanceRound();
    expect(g.round).toBe(20);
    expect(g.phase).toBe('playing');
    g.enemies.forEach((e) => { e.state = 'dead'; });
    g.step();
    expect(g.phase).toBe('won');
  });
  it('игра проиграна, когда выбиты все три мальчика игрока', () => {
    const g = newRound();
    g.player.forEach((p) => { p.state = 'dead'; });
    g.step();
    expect(g.phase).toBe('lost');
  });
});

describe('очки', () => {
  it('счёт не опускается ниже нуля после каждого события', () => {
    const a = new SnowCraftSim(1);
    a.applyScore(-5); a.applyScore(10);   // 0 -> 0 -> 10
    const b = new SnowCraftSim(1);
    b.applyScore(10); b.applyScore(-5);   // 0 -> 10 -> 5
    expect(a.score).toBe(10);
    expect(b.score).toBe(5);
  });
});

describe('снежок', () => {
  it('дальность равна силе * 2 шагов, смещение за шаг (40, 20)', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [FAR]);
    const boy = g.player[0];
    throwFrom(g, 0, boy.x, boy.y, 3);
    expect(g.balls.length).toBe(1);
    const ball = g.balls[0];
    expect(ball.range).toBe(6);
    expect(ball.dx).toBe(-40);
    expect(ball.dy).toBe(-20);
    const x0 = ball.x;
    let moved = 0, lastX = x0;
    while (g.balls.length && moved < 100) {
      const b = g.balls[0];
      const before = b.steps;
      run(g, C.SNOWBALL_TICKS);
      if (g.balls[0] && g.balls[0].steps > before) { moved++; lastX = g.balls[0].x; }
    }
    expect(moved).toBe(6);
    expect(x0 - lastX).toBe(6 * 40);
    expect(g.balls.length).toBe(0);
  });
  it('у каждой стороны на экране не больше 10 снежков', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [FAR]);
    for (let i = 0; i < 10; i++) {
      g.balls.push({ id: 100 + i, owner: 'p', x: 600, y: 600, dx: -40, dy: -20, power: 8, range: 16, steps: 0 });
    }
    g.command({ type: 'grab', index: 0, x: 900, y: 470 });
    g.command({ type: 'release', index: 0 });
    expect(g.balls.filter((b) => b.owner === 'p').length).toBe(10);
  });
  it('мальчик в состоянии удара или падения не может быть поражён повторно', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [{ x: 400, y: 300, state: 'ow', steps: 99999 }, FAR]);
    throwFrom(g, 0, SHOT.x, SHOT.y, SHOT.power);
    run(g, 120);
    expect(g.enemies[0].hits).toBe(0);
    expect(g.balls.length).toBe(0); // снежок пролетел мимо и растаял
  });
  it('быстрый снежок не пролетает сквозь цель между двумя шагами', () => {
    const g = newRound();
    g.obstacles = [];
    // границы шагов (880 - 40k) попадают на 720 и 680: оба вне зоны попадания цели в x = 700
    setEnemies(g, [{ x: 700, y: 300 }, FAR]);
    throwFrom(g, 0, 880, aim(880, 700, 300), 8);
    run(g, 120);
    expect(g.enemies[0].hits).toBe(1);
  });
});

describe('попадания', () => {
  it('мальчик компьютера выбывает с третьего попадания и приносит +10', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [{ x: 400, y: 300 }]);
    const waitReady = () => { for (let i = 0; i < 600 && g.enemies[0].state !== 'ready'; i++) g.step(); };
    throwFrom(g, 0, SHOT.x, SHOT.y, SHOT.power);
    run(g, 40);
    expect(g.enemies[0].hits).toBe(1);
    expect(g.enemies[0].state).toBe('ow');
    expect(g.score).toBe(0);
    waitReady();
    throwFrom(g, 1, SHOT.x, SHOT.y, SHOT.power);
    run(g, 40);
    expect(g.enemies[0].hits).toBe(2);
    expect(g.enemies[0].state).toBe('down');
    waitReady();
    throwFrom(g, 2, SHOT.x, SHOT.y, SHOT.power);
    run(g, 40);
    expect(g.enemies[0].hits).toBe(3);
    expect(g.enemies[0].state).toBe('dead');
    expect(g.score).toBe(10);
    expect(g.phase).toBe('roundWon');
  });
  const enemyBall = (id) => ({ id, owner: 'e', x: 840, y: 320, dx: 40, dy: 20, power: 8, range: 16, steps: 0 });
  it('мальчик игрока выбывает со второго попадания (в том числе во время оглушения)', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [FAR]);
    g.score = 3;
    const boy = g.player[0];
    boy.x = 1000; boy.y = 400;
    g.balls.push(enemyBall(1));
    run(g, 60);
    expect(boy.hits).toBe(1);
    expect(boy.state).toBe('dazed');
    g.balls.push(enemyBall(2));
    run(g, 60);
    expect(boy.hits).toBe(2);
    expect(boy.state).toBe('dead');
    expect(g.score).toBe(0); // 3 - 5 -> 0, ниже нуля не уходит
  });
  it('оглушённый мальчик игрока приходит в себя примерно через 450 тиков', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [FAR]);
    const boy = g.player[0];
    boy.x = 1000; boy.y = 400;
    g.balls.push(enemyBall(1));
    run(g, 40);
    expect(boy.state).toBe('dazed');
    run(g, 440);
    expect(boy.state).toBe('ready');
  });
});

describe('укрытия', () => {
  const FORT = { kind: 'fort', x: 620, y: 413, rx: C.FORT_RX, ry: C.FORT_RY };
  const TREE = { kind: 'tree', x: 620, y: 413, rx: C.TREE_RX, ry: C.TREE_RY };
  function shoot(obstacle) {
    const g = newRound();
    g.obstacles = obstacle ? [obstacle] : [];
    setEnemies(g, [{ x: 400, y: 300 }, FAR]);
    throwFrom(g, 0, SHOT.x, SHOT.y, SHOT.power);
    const events = [];
    for (let i = 0; i < 120; i++) { g.step(); events.push(...g.consumeEvents()); }
    return { g, events };
  }
  it('без укрытия выстрел попадает (контроль)', () => {
    expect(shoot(null).g.enemies[0].hits).toBe(1);
  });
  it('снежная крепость останавливает снежок на пути', () => {
    const { g, events } = shoot(FORT);
    expect(g.enemies[0].hits).toBe(0);
    expect(g.balls.length).toBe(0);
    expect(events.some((e) => e.type === 'blocked' && e.kind === 'fort')).toBe(true);
  });
  it('небольшая ёлка «непробиваема» для снежка', () => {
    const { g, events } = shoot(TREE);
    expect(g.enemies[0].hits).toBe(0);
    expect(events.some((e) => e.type === 'blocked' && e.kind === 'tree')).toBe(true);
  });
  it('мальчика игрока нельзя переместить внутрь препятствия', () => {
    const g = newRound();
    g.obstacles = [{ kind: 'tree', x: 960, y: 470, rx: 20, ry: 8 }];
    setEnemies(g, [FAR]);
    g.command({ type: 'grab', index: 0, x: 900, y: 470 });
    g.command({ type: 'move', index: 0, x: 960, y: 470 });
    expect(g.player[0].x).toBe(900);
    g.command({ type: 'move', index: 0, x: 940, y: 520 });
    expect(g.player[0].x).toBe(940);
  });
});

describe('управление игроком', () => {
  it('сила растёт на 1 за 5 тиков и ограничена 8', () => {
    const g = newRound();
    setEnemies(g, [FAR]);
    g.command({ type: 'grab', index: 1, x: 1010, y: 540 });
    run(g, 5);
    expect(g.player[1].power).toBe(1);
    run(g, 200);
    expect(g.player[1].power).toBe(8);
  });
  it('мальчик не выходит за диагональ и за границы поля', () => {
    const g = newRound();
    g.obstacles = [];
    setEnemies(g, [FAR]);
    g.command({ type: 'grab', index: 0, x: 900, y: 470 });
    g.command({ type: 'move', index: 0, x: 0, y: 0 });
    const b = g.player[0];
    expect(b.x).toBeGreaterThanOrEqual(SnowCraftSim.diag(b.y) + 16);
    expect(b.y).toBeGreaterThanOrEqual(C.PLAYER_Y_MIN);
    g.command({ type: 'move', index: 0, x: 99999, y: 99999 });
    expect(b.x).toBeLessThanOrEqual(C.STAGE_W - 20);
    expect(b.y).toBeLessThanOrEqual(C.PLAYER_Y_MAX);
  });
  it('pickPlayerBoy находит мальчика под курсором', () => {
    const g = newRound();
    const b = g.player[2];
    expect(g.pickPlayerBoy(b.x, b.y - 20)).toBe(2);
    expect(g.pickPlayerBoy(5, 5)).toBe(-1);
  });
  it('бросок с нулевой силой не долетает: дальность 0', () => {
    const g = newRound();
    setEnemies(g, [FAR]);
    g.command({ type: 'grab', index: 0, x: 900, y: 470 });
    g.command({ type: 'release', index: 0 });
    expect(g.balls[0].range).toBe(0);
  });
});

describe('ИИ компьютера', () => {
  it('не заходит за диагональ и в препятствия, держит не больше 10 снежков и бросает', () => {
    const g = newRound(42, 20);
    let throws = 0;
    for (let i = 0; i < 4000 && g.phase === 'playing'; i++) {
      g.step();
      for (const e of g.enemies) {
        expect(e.x).toBeLessThanOrEqual(SnowCraftSim.diag(e.y));
        expect(g.blockedForBody(e.x, e.y)).toBe(false);
      }
      expect(g.balls.filter((b) => b.owner === 'e').length).toBeLessThanOrEqual(C.MAX_SNOWBALLS);
      throws += g.consumeEvents().filter((ev) => ev.type === 'throw').length;
    }
    expect(throws).toBeGreaterThan(5);
  });
  it('сила броска компьютера от 5 до 8', () => {
    const g = newRound(7, 10);
    const powers = new Set();
    for (let i = 0; i < 3000 && g.phase === 'playing'; i++) {
      g.step();
      for (const ev of g.consumeEvents()) if (ev.type === 'throw' && ev.owner === 'e') powers.add(ev.power);
    }
    expect(Math.min(...powers)).toBeGreaterThanOrEqual(5);
    expect(Math.max(...powers)).toBeLessThanOrEqual(8);
  });
});

describe('детерминизм', () => {
  function script(seed) {
    const g = newRound(seed, 5);
    for (let i = 0; i < 900; i++) {
      if (i === 30) g.command({ type: 'grab', index: 0, x: 900, y: 470 });
      if (i === 40) g.command({ type: 'move', index: 0, x: 920, y: 450 });
      if (i === 80) g.command({ type: 'release', index: 0 });
      g.step();
    }
    return g.stateHash();
  }
  it('одинаковый seed и ввод дают одинаковое состояние', () => {
    expect(script(123)).toBe(script(123));
  });
  it('разный seed даёт разное состояние', () => {
    expect(script(123)).not.toBe(script(124));
  });
  it('счётчик врагов согласован с состояниями', () => {
    const g = newRound(3, 3);
    expect(g.remainingEnemies()).toBe(5);
  });
});
