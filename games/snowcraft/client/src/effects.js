// Визуальные эффекты (частицы и всплывающие числа). Не влияют на симуляцию.
import { HAND_HEIGHT } from './config.js';

export class Effects {
  constructor() {
    this.items = [];
    this.seed = 12345;
  }

  clear() {
    this.items.length = 0;
  }

  // Небольшой собственный генератор: эффектам не нужен seed игры.
  _r() {
    this.seed = (Math.imul(this.seed, 1664525) + 1013904223) >>> 0;
    return this.seed / 4294967296;
  }

  _puff(x, y, n, speed, color, life, r) {
    for (let i = 0; i < n; i++) {
      const a = this._r() * Math.PI * 2;
      const s = speed * (0.4 + this._r() * 0.8);
      this.items.push({
        k: 'p', x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s - speed * 0.5,
        life: life * (0.7 + this._r() * 0.6), max: life, r: r * (0.6 + this._r() * 0.8), color,
      });
    }
  }

  handle(events) {
    for (const e of events) {
      switch (e.type) {
        case 'splat':
          this._puff(e.x, e.y + HAND_HEIGHT, 7, 60, '#ffffff', 380, 3);
          break;
        case 'blocked':
          this._puff(e.x, e.y + HAND_HEIGHT - 6, 9, 70, e.kind === 'tree' || e.kind === 'bigTree' ? '#e6f2ff' : '#ffffff', 420, 3.2);
          break;
        case 'hit':
          this._puff(e.x, e.y - 28, 10, 90, '#ffffff', 420, 3.5);
          this.items.push({ k: 's', x: e.x, y: e.y - 30, life: 260, max: 260 });
          break;
        case 'down':
          this._puff(e.x, e.y - 10, 16, 110, '#dff0ff', 520, 4);
          break;
        case 'score':
          this.items.push({
            k: 't', x: e.x, y: e.y - 6, life: 900, max: 900,
            text: e.delta > 0 ? `+${e.delta}` : `\u2212${-e.delta}`,
            color: e.delta > 0 ? '#1c8c46' : '#d2373a',
          });
          break;
        default:
      }
    }
  }

  update(dt) {
    const s = dt / 1000;
    for (const it of this.items) {
      it.life -= dt;
      if (it.k === 'p') {
        it.x += it.vx * s;
        it.y += it.vy * s;
        it.vy += 160 * s;
      } else if (it.k === 't') {
        it.y -= 24 * s;
      }
    }
    this.items = this.items.filter((it) => it.life > 0);
  }

  draw(ctx) {
    for (const it of this.items) {
      const a = Math.max(0, Math.min(1, it.life / it.max));
      if (it.k === 'p') {
        ctx.globalAlpha = a;
        ctx.fillStyle = it.color;
        ctx.beginPath();
        ctx.arc(it.x, it.y, it.r, 0, Math.PI * 2);
        ctx.fill();
      } else if (it.k === 's') {
        const t = 1 - a;
        const r = 6 + t * 14;
        ctx.globalAlpha = a;
        ctx.strokeStyle = '#ffd23f';
        ctx.lineWidth = 2.5;
        ctx.beginPath();
        for (let i = 0; i < 4; i++) {
          const ang = (Math.PI / 2) * i + Math.PI / 4;
          ctx.moveTo(it.x + Math.cos(ang) * r * 0.45, it.y + Math.sin(ang) * r * 0.45);
          ctx.lineTo(it.x + Math.cos(ang) * r, it.y + Math.sin(ang) * r);
        }
        ctx.stroke();
      } else if (it.k === 't') {
        ctx.globalAlpha = Math.min(1, a * 1.6);
        ctx.font = '800 17px ui-rounded, "Segoe UI", system-ui, sans-serif';
        ctx.textAlign = 'center';
        ctx.lineWidth = 4;
        ctx.strokeStyle = 'rgba(255,255,255,0.95)';
        ctx.strokeText(it.text, it.x, it.y);
        ctx.fillStyle = it.color;
        ctx.fillText(it.text, it.x, it.y);
      }
    }
    ctx.globalAlpha = 1;
  }
}
