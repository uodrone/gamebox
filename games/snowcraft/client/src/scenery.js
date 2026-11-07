// Декорации: снежные крепости, новогодние ёлки, снегопад. Рисуются кодом, как и остальная графика.
import { STAGE_W, STAGE_H } from './config.js';

export class Scenery {
  static hash(n) {
    let h = Math.imul(n ^ 0x9e3779b9, 0x85ebca6b);
    h ^= h >>> 13;
    h = Math.imul(h, 0xc2b2ae35);
    h ^= h >>> 16;
    return (h >>> 0) / 4294967296;
  }

  static blob(ctx, cx, cy, rx, ry, c) {
    const g = ctx.createRadialGradient(cx - rx * 0.35, cy - ry * 0.45, Math.min(rx, ry) * 0.1, cx, cy, Math.max(rx, ry) * 1.1);
    g.addColorStop(0, c[0]);
    g.addColorStop(0.55, c[1]);
    g.addColorStop(1, c[2]);
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.ellipse(cx, cy, rx, ry, 0, 0, Math.PI * 2);
    ctx.fill();
  }

  static SNOW = ['#ffffff', '#e2edf9', '#86a8d2'];

  static softShadow(ctx, x, y, rx, ry, a) {
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(1, ry / rx);
    const g = ctx.createRadialGradient(0, 0, 1, 0, 0, rx);
    g.addColorStop(0, `rgba(45,75,120,${a})`);
    g.addColorStop(1, 'rgba(45,75,120,0)');
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(0, 0, rx, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  static star(ctx, x, y, r, fill) {
    ctx.fillStyle = fill;
    ctx.beginPath();
    for (let i = 0; i < 10; i++) {
      const rr = i % 2 === 0 ? r : r * 0.45;
      const a = -Math.PI / 2 + (Math.PI / 5) * i;
      const px = x + Math.cos(a) * rr, py = y + Math.sin(a) * rr;
      if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
    }
    ctx.closePath();
    ctx.fill();
  }

  static FORT = { w: 150, h: 70, ox: 75, oy: 52 };

  /** Крепость-«подкова» из пухлых сугробов. Открытая сторона смотрит вправо. */
  static paintFort(ctx) {
    Scenery.softShadow(ctx, 2, 3, 66, 16, 0.28);
    const blobs = [];
    const n = 13;
    for (let i = 0; i < n; i++) {
      const t = i / (n - 1);
      const a = 0.32 * Math.PI + t * 1.36 * Math.PI; // дуга с разрывом справа
      const r = 12 + 7 * Math.sin(t * Math.PI) + Scenery.hash(i + 7) * 2.2;
      blobs.push({
        x: Math.cos(a) * 48, y: -6 + Math.sin(a) * 15 - r * 0.45, rx: r * 1.3, ry: r * 0.92,
      });
    }
    blobs.sort((p, q) => p.y - q.y);
    for (const b of blobs) { // синеватая тень под каждым сугробом
      ctx.fillStyle = 'rgba(110,145,190,0.45)';
      ctx.beginPath(); ctx.ellipse(b.x + 2, b.y + b.ry * 0.7, b.rx * 0.95, b.ry * 0.75, 0, 0, Math.PI * 2); ctx.fill();
    }
    for (const b of blobs) Scenery.blob(ctx, b.x, b.y, b.rx, b.ry, Scenery.SNOW);
    for (const b of blobs) { // лёгкий блик сверху
      ctx.fillStyle = 'rgba(255,255,255,0.85)';
      ctx.beginPath(); ctx.ellipse(b.x - b.rx * 0.25, b.y - b.ry * 0.45, b.rx * 0.42, b.ry * 0.26, -0.2, 0, Math.PI * 2); ctx.fill();
    }
  }

  static TREE_SMALL = {
    w: 48, h: 70, ox: 24, oy: 62,
    tiers: [{ y: -8, hw: 18, h: 22 }, { y: -22, hw: 14, h: 21 }, { y: -36, hw: 10, h: 20 }],
    starY: -57, starR: 5.4,
    baubles: [[-9, -13, 2.6], [10, -16, 2.6], [-5, -27, 2.4], [7, -31, 2.4], [0, -43, 2.2]],
    lights: [[-12, -10], [0, -19], [12, -12], [-8, -25], [8, -26], [-3, -38], [4, -41]],
    gifts: false,
  };

  static TREE_BIG = {
    w: 92, h: 150, ox: 46, oy: 138,
    tiers: [{ y: -12, hw: 38, h: 40 }, { y: -40, hw: 31, h: 38 }, { y: -66, hw: 23, h: 36 }, { y: -90, hw: 15, h: 34 }],
    starY: -130, starR: 9.5,
    baubles: [[-22, -22, 4], [18, -26, 4], [-8, -34, 3.6], [24, -48, 3.6], [-18, -54, 3.6], [6, -62, 3.4],
      [-9, -76, 3.2], [12, -80, 3.2], [0, -100, 3]],
    lights: [[-30, -16], [-12, -20], [10, -17], [28, -20], [-22, -44], [0, -48], [20, -45], [-14, -70], [6, -72],
      [16, -68], [-6, -94], [5, -98], [-26, -34], [24, -36]],
    gifts: true,
  };

  static TREES = { small: Scenery.TREE_SMALL, big: Scenery.TREE_BIG };

  static paintFir(ctx, T) {
    Scenery.softShadow(ctx, 3, 2, T.gifts ? 44 : 22, T.gifts ? 9 : 5, 0.28);
    // ствол
    const tg = ctx.createLinearGradient(-4, 0, 4, 0);
    tg.addColorStop(0, '#8a5a3a'); tg.addColorStop(1, '#4a2d1a');
    ctx.fillStyle = tg;
    ctx.fillRect(-3.4, T.tiers[0].y - 2, 6.8, 11);

    T.tiers.forEach((t, i) => {
      const g = ctx.createLinearGradient(-t.hw, 0, t.hw, 0);
      g.addColorStop(0, '#46a96c'); g.addColorStop(0.5, '#2a7c4c'); g.addColorStop(1, '#17492f');
      ctx.fillStyle = g;
      ctx.beginPath();
      ctx.moveTo(-t.hw, t.y);
      ctx.quadraticCurveTo(0, t.y + t.hw * 0.22, t.hw, t.y);
      ctx.lineTo(0, t.y - t.h);
      ctx.closePath();
      ctx.fill();
      // снег на ветках: шапка и «кружево» по краю
      ctx.fillStyle = '#f7fbff';
      ctx.beginPath();
      ctx.moveTo(0, t.y - t.h);
      ctx.lineTo(-t.hw * 0.5, t.y - t.h * 0.5);
      ctx.quadraticCurveTo(-t.hw * 0.22, t.y - t.h * 0.36, 0, t.y - t.h * 0.52);
      ctx.quadraticCurveTo(t.hw * 0.22, t.y - t.h * 0.36, t.hw * 0.5, t.y - t.h * 0.5);
      ctx.closePath();
      ctx.fill();
      for (let k = -2; k <= 2; k++) {
        ctx.fillStyle = 'rgba(247,251,255,0.9)';
        ctx.beginPath();
        ctx.ellipse(k * t.hw * 0.36, t.y + t.hw * 0.06 - Math.abs(k) * 1.2, t.hw * 0.17, t.hw * 0.07, 0, 0, Math.PI * 2);
        ctx.fill();
      }
      if (T.gifts) { // золотая гирлянда по ярусу
        ctx.strokeStyle = '#f2c14e';
        ctx.lineWidth = 1.6;
        ctx.beginPath();
        ctx.moveTo(-t.hw * 0.72, t.y - t.h * 0.28);
        ctx.quadraticCurveTo(0, t.y + t.hw * 0.05, t.hw * 0.72, t.y - t.h * 0.28);
        ctx.stroke();
      }
    });

    const colors = ['#e5484d', '#4d7cfe', '#f2c14e', '#c04de5'];
    T.baubles.forEach(([x, y, r], i) => {
      const c = colors[i % colors.length];
      Scenery.blob(ctx, x, y, r, r, ['#ffffff', c, '#00000055'].map((v, k) => (k === 1 ? c : v)));
      ctx.fillStyle = 'rgba(255,255,255,0.8)';
      ctx.beginPath(); ctx.arc(x - r * 0.35, y - r * 0.4, r * 0.28, 0, Math.PI * 2); ctx.fill();
    });

    if (T.gifts) { // подарки под ёлкой
      Scenery.paintGift(ctx, -38, 3, 15, 13, '#d9423b');
      Scenery.paintGift(ctx, 24, 4, 17, 11, '#3f63d1');
      Scenery.paintGift(ctx, 10, 5, 11, 9, '#2f9b57');
    }

    // звезда
    const glow = ctx.createRadialGradient(0, T.starY, 1, 0, T.starY, T.starR * 2.4);
    glow.addColorStop(0, 'rgba(255,225,120,0.75)');
    glow.addColorStop(1, 'rgba(255,225,120,0)');
    ctx.fillStyle = glow;
    ctx.beginPath(); ctx.arc(0, T.starY, T.starR * 2.4, 0, Math.PI * 2); ctx.fill();
    Scenery.star(ctx, 0, T.starY, T.starR, '#ffd23f');
    Scenery.star(ctx, -0.6, T.starY - 0.6, T.starR * 0.5, '#fff3b0');
  }

  /** Подарок под большой ёлкой: коробка, тень, лента и бант. */
  static paintGift(ctx, x, y, w, h, c) {
    ctx.fillStyle = c;
    ctx.fillRect(x, y - h, w, h);
    ctx.fillStyle = 'rgba(0,0,0,0.18)';
    ctx.fillRect(x + w * 0.7, y - h, w * 0.3, h);
    ctx.fillStyle = '#f2c14e';
    ctx.fillRect(x + w / 2 - 1.2, y - h, 2.4, h);
    ctx.fillRect(x, y - h / 2 - 1.2, w, 2.4);
    ctx.beginPath(); ctx.arc(x + w / 2 - 2.4, y - h - 1.5, 2.2, 0, Math.PI * 2); ctx.arc(x + w / 2 + 2.4, y - h - 1.5, 2.2, 0, Math.PI * 2); ctx.fill();
  }

  static paintTree(ctx, T) {
    Scenery.paintFir(ctx, T);
  }

  /** Мигающие огоньки гирлянды (рисуются каждый кадр поверх готового спрайта). */
  static drawTreeLights(ctx, o, time) {
    const T = o.kind === 'bigTree' ? Scenery.TREE_BIG : Scenery.TREE_SMALL;
    const colors = ['#ff4b55', '#ffd23f', '#4dd37b', '#58a6ff'];
    const phase = Math.floor(time / 450);
    T.lights.forEach(([lx, ly], i) => {
      const c = colors[(i + phase) % colors.length];
      const x = o.x + lx, y = o.y + ly;
      const r = T.gifts ? 2.6 : 1.9;
      const g = ctx.createRadialGradient(x, y, 0, x, y, r * 3.2);
      g.addColorStop(0, c);
      g.addColorStop(0.35, c + '99');
      g.addColorStop(1, c + '00');
      ctx.fillStyle = g;
      ctx.beginPath(); ctx.arc(x, y, r * 3.2, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.beginPath(); ctx.arc(x, y, r * 0.55, 0, Math.PI * 2); ctx.fill();
    });
  }

  static drawSnowfall(ctx, time) {
    for (let i = 0; i < 90; i++) {
      const sx = Scenery.hash(i * 7 + 500), sy = Scenery.hash(i * 7 + 501), sp = 0.4 + Scenery.hash(i * 7 + 502) * 0.9;
      const x = (((sx * STAGE_W + Math.sin(time / 1100 + i) * 16) % STAGE_W) + STAGE_W) % STAGE_W;
      const y = (sy * STAGE_H + time * 0.03 * sp) % STAGE_H;
      ctx.globalAlpha = 0.5 + 0.35 * sp / 1.3;
      ctx.fillStyle = '#c3d8ee';
      ctx.beginPath(); ctx.arc(x, y, 1.2 + sp * 1.5, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.beginPath(); ctx.arc(x - 0.4, y - 0.4, 0.6 + sp * 0.7, 0, Math.PI * 2); ctx.fill();
    }
    ctx.globalAlpha = 1;
  }
}
