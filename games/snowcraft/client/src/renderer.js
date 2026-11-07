// Отрисовка на Canvas 2D. Графика целиком процедурная: внешних файлов нет.
// Стиль: «псевдо-3D» — объёмные мягкие формы с градиентами, светлое поле, мягкие тени.
// Персонажи рисуются один раз в заготовки (спрайты) при смене размера, затем только копируются на холст.
import { STAGE_W, STAGE_H, MAX_POWER, HAND_HEIGHT } from './config.js';
import { SnowCraftSim } from './sim.js';
import { Scenery } from './scenery.js';
import { RendererArt } from './renderer-art.js';

export class Renderer {
  constructor(makeCanvas = RendererArt.defaultMakeCanvas) {
    this.makeCanvas = makeCanvas;
    this.bg = null;
    this.sprites = null;
    this.scale = 1;
  }

  /** Размер холста в пикселях устройства. */
  setSize(w, h) {
    this.scale = w / STAGE_W;
    this.bg = this.makeCanvas(w, h);
    const ctx = this.bg.getContext('2d');
    ctx.setTransform(this.scale, 0, 0, this.scale, 0, 0);
    RendererArt.drawBackground(ctx);
    this.sprites = RendererArt.buildSprites(this.makeCanvas, this.scale);
  }

  draw(ctx, game, fx, time) {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    if (this.bg) ctx.drawImage(this.bg, 0, 0);
    ctx.setTransform(this.scale, 0, 0, this.scale, 0, 0);
    if (!game || !this.sprites) return;
    const spr = this.sprites;

    const items = [];
    for (const e of game.enemies) items.push({ y: e.y + (e.state === 'dead' || e.state === 'down' ? -50 : 0), f: () => RendererArt.drawBoy(ctx, e, 'e', time, spr) });
    for (const p of game.player) items.push({ y: p.y + (p.state === 'dead' ? -50 : 0), f: () => RendererArt.drawBoy(ctx, p, 'p', time, spr) });
    for (const b of game.balls) items.push({ y: b.y + HAND_HEIGHT, f: () => RendererArt.drawBall(ctx, b) });
    for (const o of game.obstacles) {
      const sp = spr.obs[o.kind];
      if (!sp) continue;
      const flip = o.kind === 'fort' && o.x > SnowCraftSim.diag(o.y) ? -1 : 1; // крепость игрока открыта в другую сторону
      items.push({
        y: o.y,
        f: () => {
          ctx.save();
          ctx.translate(o.x, o.y);
          ctx.scale(flip, 1);
          ctx.drawImage(sp.canvas, -sp.ox, -sp.oy, sp.w, sp.h);
          ctx.restore();
          if (o.kind !== 'fort') Scenery.drawTreeLights(ctx, o, time);
        },
      });
    }
    items.sort((a, b) => a.y - b.y);
    for (const it of items) it.f();

    for (const p of game.player) if (p.state === 'charging') RendererArt.drawPowerMeter(ctx, p);
    for (const e of game.enemies) if (e.state === 'charging') RendererArt.drawPowerMeter(ctx, e);
    Scenery.drawSnowfall(ctx, time);
    if (fx) fx.draw(ctx);
  }
}
