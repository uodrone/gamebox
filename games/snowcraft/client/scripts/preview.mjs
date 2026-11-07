// Рисует кадры игры в PNG (нужен dev-пакет @napi-rs/canvas) — быстрая проверка графики без браузера.
import { createCanvas } from '@napi-rs/canvas';
import { writeFileSync, mkdirSync } from 'node:fs';
import { Renderer } from '../src/renderer.js';
import { Effects } from '../src/effects.js';
import { STAGE_W, STAGE_H } from '../src/config.js';
import { SnowCraftSim } from '../src/sim.js';

mkdirSync('preview', { recursive: true });
const make = (w, h) => createCanvas(w, h);
const S = 2; // масштаб кадров
const renderer = new Renderer(make);
renderer.setSize(STAGE_W * S, STAGE_H * S);
const canvas = createCanvas(STAGE_W * S, STAGE_H * S);
const ctx = canvas.getContext('2d');
const fx = new Effects();
const g = new SnowCraftSim(7);
g.startRound(4);

function save(name, crop) {
  renderer.draw(ctx, g, fx, 1000 + g.tick * 16);
  const [cx, cy, cw, ch, out] = crop || [0, 0, STAGE_W, STAGE_H, 1184];
  const o = createCanvas(out, Math.round((out * ch) / cw));
  const oc = o.getContext('2d');
  oc.drawImage(canvas, cx * S, cy * S, cw * S, ch * S, 0, 0, o.width, o.height);
  writeFileSync(`preview/${name}.png`, o.toBuffer('image/png'));
}

save('10-full-start');
for (let t = 0; t < 2400 && g.phase === 'playing'; t++) {
  if (t === 100) g.command({ type: 'grab', index: 0, x: 900, y: 470 });
  if (t === 200) g.command({ type: 'move', index: 0, x: 900, y: 430 });
  if (t === 260) g.command({ type: 'release', index: 0 });
  g.step();
  fx.handle(g.consumeEvents());
  fx.update(16);
  if (t === 220) save('11-charging-detail', [640, 300, 544, 340, 1088]);
  if (t === 900) save('12-full-fight');
}
save('13-top-right-tree', [884, 20, 300, 260, 900]);
save('14-fort-computer', [250, 130, 300, 200, 900]);
console.log('ok', g.phase, g.obstacles.map((o) => `${o.kind}@${o.x},${o.y}`).join(' '));
