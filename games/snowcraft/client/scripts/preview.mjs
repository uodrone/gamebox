// Рисует кадры игры в PNG (нужен dev-пакет @napi-rs/canvas) — быстрая проверка графики без браузера.
import { createCanvas } from '@napi-rs/canvas';
import { writeFileSync, mkdirSync } from 'node:fs';
import { Renderer } from '../src/renderer.js';
import { Effects } from '../src/effects.js';
import { STAGE_W, STAGE_H } from '../src/config.js';
import { SnowCraftSim } from '../src/sim.js';

class PreviewRenderer {
  static SCALE = 2; // масштаб кадров
  static OUT_DIR = 'preview';

  constructor(seed = 7, round = 4) {
    const s = PreviewRenderer.SCALE;
    this.renderer = new Renderer((w, h) => createCanvas(w, h));
    this.renderer.setSize(STAGE_W * s, STAGE_H * s);
    this.canvas = createCanvas(STAGE_W * s, STAGE_H * s);
    this.ctx = this.canvas.getContext('2d');
    this.fx = new Effects();
    this.game = new SnowCraftSim(seed);
    this.game.startRound(round);
  }

  /** Сохранить кадр целиком или фрагмент [x, y, ширина, высота, ширина PNG]. */
  save(name, crop = [0, 0, STAGE_W, STAGE_H, 1184]) {
    const s = PreviewRenderer.SCALE;
    const g = this.game;
    this.renderer.draw(this.ctx, g, this.fx, 1000 + g.tick * 16);
    const [cx, cy, cw, ch, out] = crop;
    const o = createCanvas(out, Math.round((out * ch) / cw));
    o.getContext('2d').drawImage(this.canvas, cx * s, cy * s, cw * s, ch * s, 0, 0, o.width, o.height);
    writeFileSync(`${PreviewRenderer.OUT_DIR}/${name}.png`, o.toBuffer('image/png'));
  }

  /** Сценарий: старт раунда, набор силы, бросок, разгар боя, крупные планы декораций. */
  run() {
    mkdirSync(PreviewRenderer.OUT_DIR, { recursive: true });
    const g = this.game;
    this.save('10-full-start');
    for (let t = 0; t < 2400 && g.phase === 'playing'; t++) {
      if (t === 100) g.command({ type: 'grab', index: 0, x: 900, y: 470 });
      if (t === 200) g.command({ type: 'move', index: 0, x: 900, y: 430 });
      if (t === 260) g.command({ type: 'release', index: 0 });
      g.step();
      this.fx.handle(g.consumeEvents());
      this.fx.update(16);
      if (t === 220) this.save('11-charging-detail', [640, 300, 544, 340, 1088]);
      if (t === 900) this.save('12-full-fight');
    }
    this.save('13-top-right-tree', [884, 20, 300, 260, 900]);
    this.save('14-fort-computer', [250, 130, 300, 200, 900]);
    console.log('ok', g.phase, g.obstacles.map((o) => `${o.kind}@${o.x},${o.y}`).join(' '));
  }
}

new PreviewRenderer().run();
