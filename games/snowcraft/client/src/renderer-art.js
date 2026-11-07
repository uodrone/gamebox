// Примитивы рисования персонажей, снежков и фона (заготовки для Renderer).
import { STAGE_W, STAGE_H, MAX_POWER, HAND_HEIGHT } from './config.js';
import { Scenery } from './scenery.js';

export class RendererArt {
  static SPR_W = 48; // заготовка и положение ног (единицы сцены)

  static SPR_H = 56;

  static SPR_OX = 24;

  static SPR_OY = 50;

  static TEAM = {
    p: { // игрок: красные, виден со спины
      coat: ['#ff7f6e', '#c71d14', '#6f0f0a'], hood: ['#ff8a79', '#d3281e', '#7a120c'], front: false,
    },
    e: { // компьютер: зелёные, виден спереди
      coat: ['#86e486', '#27a53a', '#12631f'], hood: ['#93ea93', '#2fb142', '#156d24'], front: true,
    },
  };

  static BLUE = ['#9a96f5', '#5a56d0', '#2a2884'];

  static MITT = ['#ffffff', '#f3f4f6', '#b2bac6'];

  static SKIN = ['#fff1e4', '#f4cfae', '#c8916a'];

  static SNOW = ['#ffffff', '#eef5fc', '#a8c5e2'];

  static defaultMakeCanvas(w, h) {
    const c = document.createElement('canvas');
    c.width = w;
    c.height = h;
    return c;
  }

  static hash(n) {
    let h = Math.imul(n ^ 0x9e3779b9, 0x85ebca6b);
    h ^= h >>> 13;
    h = Math.imul(h, 0xc2b2ae35);
    h ^= h >>> 16;
    return (h >>> 0) / 4294967296;
  }

  static rrect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.lineTo(x + w - r, y);
    ctx.quadraticCurveTo(x + w, y, x + w, y + r);
    ctx.lineTo(x + w, y + h - r);
    ctx.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
    ctx.lineTo(x + r, y + h);
    ctx.quadraticCurveTo(x, y + h, x, y + h - r);
    ctx.lineTo(x, y + r);
    ctx.quadraticCurveTo(x, y, x + r, y);
    ctx.closePath();
  }

  /** Объёмный эллипс: подсветка сверху-слева, тёмный край снизу-справа. */
  static blob(ctx, cx, cy, rx, ry, c, rot = 0) {
    const g = ctx.createRadialGradient(cx - rx * 0.35, cy - ry * 0.4, Math.min(rx, ry) * 0.08, cx, cy, Math.max(rx, ry) * 1.08);
    g.addColorStop(0, c[0]);
    g.addColorStop(0.5, c[1]);
    g.addColorStop(1, c[2]);
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.ellipse(cx, cy, rx, ry, rot, 0, Math.PI * 2);
    ctx.fill();
  }

  /** Пухлый рукав с белой варежкой на конце. */
  static sleeve(ctx, x1, y1, x2, y2, col, w = 6) {
    ctx.lineCap = 'round';
    ctx.strokeStyle = col[2];
    ctx.lineWidth = w;
    ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
    ctx.strokeStyle = col[1];
    ctx.lineWidth = w * 0.8;
    ctx.beginPath(); ctx.moveTo(x1 - 0.4, y1 - 0.4); ctx.lineTo(x2 - 0.4, y2 - 0.4); ctx.stroke();
    ctx.strokeStyle = col[0];
    ctx.globalAlpha = 0.45;
    ctx.lineWidth = w * 0.26;
    ctx.beginPath(); ctx.moveTo(x1 - 1.1, y1 - 1.2); ctx.lineTo(x2 - 1.1, y2 - 1.2); ctx.stroke();
    ctx.globalAlpha = 1;
    RendererArt.blob(ctx, x2, y2, 3.4, 3.2, RendererArt.MITT);
  }

  static snowball(ctx, x, y, r) {
    RendererArt.blob(ctx, x, y, r, r, RendererArt.SNOW);
    ctx.strokeStyle = 'rgba(120,160,205,0.5)';
    ctx.lineWidth = 0.6;
    ctx.beginPath();
    ctx.arc(x, y, r, 0, Math.PI * 2);
    ctx.stroke();
  }

  /** Мальчик в парке с капюшоном, лицом вправо; ноги в точке (0, 0). pose: stand | raise | throw | hurt. */
  static paintChar(ctx, team, pose) {
    const T = RendererArt.TEAM[team];
    const front = T.front;
    const hurt = pose === 'hurt';

    // ботинки
    RendererArt.blob(ctx, -4.2, -2.4, 4.6, 3, RendererArt.BLUE);
    RendererArt.blob(ctx, 4.4, -2.4, 4.6, 3, RendererArt.BLUE);

    // дальняя рука
    RendererArt.sleeve(ctx, -8.6, -17.5, pose === 'throw' ? -11.5 : -10.6, -8.5, T.coat);

    // парка
    RendererArt.blob(ctx, 0, -13.2, 10.2, 8.8, T.coat);
    ctx.strokeStyle = 'rgba(0,0,0,0.16)';
    ctx.lineWidth = 0.9;
    ctx.beginPath(); ctx.ellipse(0, -13.4, 9.2, 5.4, 0, 0.15 * Math.PI, 0.85 * Math.PI); ctx.stroke();
    if (front) {
      ctx.strokeStyle = 'rgba(0,0,0,0.26)';
      ctx.beginPath(); ctx.moveTo(0.8, -19); ctx.lineTo(0.8, -6.2); ctx.stroke();
    }

    // капюшон
    RendererArt.blob(ctx, 0, -25.2, 9.9, 9, T.hood);
    if (front) {
      RendererArt.blob(ctx, 0.9, -24.2, 6.1, 5.6, RendererArt.SKIN);
      ctx.strokeStyle = T.coat[2];
      ctx.globalAlpha = 0.55;
      ctx.lineWidth = 1.3;
      ctx.beginPath(); ctx.ellipse(0.9, -24.2, 6.1, 5.6, 0, 0, Math.PI * 2); ctx.stroke();
      ctx.globalAlpha = 1;
      for (const sx of [-3.4, 5]) {
        const g = ctx.createRadialGradient(sx, -22.2, 0, sx, -22.2, 2.6);
        g.addColorStop(0, 'rgba(255,110,110,0.5)');
        g.addColorStop(1, 'rgba(255,110,110,0)');
        ctx.fillStyle = g;
        ctx.beginPath(); ctx.arc(sx, -22.2, 2.6, 0, Math.PI * 2); ctx.fill();
      }
      ctx.fillStyle = '#2b2028';
      ctx.strokeStyle = '#2b2028';
      ctx.lineWidth = 1.1;
      if (hurt) {
        for (const sx of [-1.7, 3.5]) {
          ctx.beginPath();
          ctx.moveTo(sx - 1.4, -26.4); ctx.lineTo(sx + 0.9, -25.2); ctx.lineTo(sx - 1.4, -24);
          ctx.stroke();
        }
        ctx.beginPath(); ctx.ellipse(1.1, -21, 1.2, 1.5, 0, 0, Math.PI * 2); ctx.fill();
      } else {
        for (const sx of [-1.7, 3.5]) {
          ctx.beginPath(); ctx.ellipse(sx, -25.2, 1, 1.4, 0, 0, Math.PI * 2); ctx.fill();
          ctx.fillStyle = '#ffffff';
          ctx.beginPath(); ctx.arc(sx - 0.3, -25.7, 0.4, 0, Math.PI * 2); ctx.fill();
          ctx.fillStyle = '#2b2028';
        }
        ctx.strokeStyle = '#a5483f';
        ctx.lineWidth = 0.9;
        ctx.beginPath(); ctx.arc(1.6, -22.6, 1.8, 0.2 * Math.PI, 0.8 * Math.PI); ctx.stroke();
      }
    } else {
      // со спины: шов капюшона, граница капюшона и воротника, блик
      ctx.strokeStyle = 'rgba(0,0,0,0.2)';
      ctx.lineWidth = 0.9;
      ctx.beginPath(); ctx.moveTo(-0.6, -33.6); ctx.quadraticCurveTo(-1.6, -26, -0.6, -18.2); ctx.stroke();
      ctx.beginPath(); ctx.ellipse(0, -18.6, 8.6, 2.3, 0, 0.05 * Math.PI, 0.95 * Math.PI); ctx.stroke();
      ctx.fillStyle = 'rgba(255,255,255,0.85)';
      ctx.beginPath(); ctx.ellipse(3.6, -29.2, 1.9, 1.5, 0.4, 0, Math.PI * 2); ctx.fill();
    }

    // ближняя рука и снежок
    if (pose === 'raise') {
      RendererArt.sleeve(ctx, 7.6, -18, 11, -28.5, T.coat);
      RendererArt.snowball(ctx, 11.8, -34.6, 3.9);
    } else if (pose === 'throw') {
      RendererArt.sleeve(ctx, 7.8, -17.5, 16, -14, T.coat);
    } else {
      RendererArt.sleeve(ctx, 8.6, -17.5, 10.6, -8.5, T.coat);
    }
  }

  static buildSprites(makeCanvas, scale) {
    const out = { p: {}, e: {}, scale };
    for (const team of ['p', 'e']) {
      for (const pose of ['stand', 'raise', 'throw', 'hurt']) {
        const c = makeCanvas(Math.ceil(RendererArt.SPR_W * scale), Math.ceil(RendererArt.SPR_H * scale));
        const ctx = c.getContext('2d');
        ctx.setTransform(scale, 0, 0, scale, RendererArt.SPR_OX * scale, RendererArt.SPR_OY * scale);
        RendererArt.paintChar(ctx, team, pose);
        out[team][pose] = c;
      }
    }
    const obs = {
      fort: RendererArt.makeLayer(makeCanvas, scale, Scenery.FORT.w, Scenery.FORT.h, (ctx) => Scenery.paintFort(ctx)),
      tree: RendererArt.makeLayer(makeCanvas, scale, Scenery.TREES.small.w, Scenery.TREES.small.h, (ctx) => Scenery.paintTree(ctx, Scenery.TREES.small)),
      bigTree: RendererArt.makeLayer(makeCanvas, scale, Scenery.TREES.big.w, Scenery.TREES.big.h, (ctx) => Scenery.paintTree(ctx, Scenery.TREES.big)),
    };
    const org = { fort: Scenery.FORT, tree: Scenery.TREES.small, bigTree: Scenery.TREES.big };
    out.obs = {};
    for (const [k, v] of Object.entries(obs)) {
      const ctx = v.c.getContext('2d');
      ctx.setTransform(scale, 0, 0, scale, org[k].ox * scale, org[k].oy * scale);
      v.paint(ctx);
      out.obs[k] = { canvas: v.c, w: org[k].w, h: org[k].h, ox: org[k].ox, oy: org[k].oy };
    }
    return out;
  }

  /** Пустой холст под заготовку декорации и функция, которая её нарисует. */
  static makeLayer(makeCanvas, scale, w, h, paint) {
    return { c: makeCanvas(Math.ceil(w * scale), Math.ceil(h * scale)), paint };
  }

  static poseFor(state) {
    switch (state) {
      case 'charging': case 'windup': case 'cock': return 'raise';
      case 'throw': case 'toss': return 'throw';
      case 'ow': case 'dazed': case 'down': case 'dead': return 'hurt';
      default: return 'stand';
    }
  }

  static softShadow(ctx, x, y, rx, a = 0.34) {
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(1, 0.34);
    const g = ctx.createRadialGradient(0, 0, 1, 0, 0, rx);
    g.addColorStop(0, `rgba(45,75,120,${a})`);
    g.addColorStop(1, 'rgba(45,75,120,0)');
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(0, 0, rx, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  static drawStar(ctx, x, y, r) {
    ctx.beginPath();
    for (let i = 0; i < 8; i++) {
      const rr = i % 2 === 0 ? r : r * 0.4;
      const a = (Math.PI / 4) * i;
      const px = x + Math.cos(a) * rr;
      const py = y + Math.sin(a) * rr;
      if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
    }
    ctx.closePath();
    ctx.fill();
  }

  static drawBoy(ctx, b, team, time, spr) {
    const dir = team === 'p' ? -1 : 1; // игрок бросает влево-вверх, компьютер вправо-вниз
    const st = b.state;
    const lying = st === 'down' || st === 'dead';
    const dazed = st === 'dazed';
    const hurtFlash = (st === 'ow' || dazed) && Math.floor(time / 90) % 2 === 0;
    const walk = st === 'walk';

    RendererArt.softShadow(ctx, lying ? b.x - dir * 9 : b.x, b.y + 1, lying ? 20 : 12.5, st === 'dead' ? 0.2 : 0.34);

    ctx.save();
    ctx.translate(b.x, b.y);
    if (lying) ctx.rotate(-dir * Math.PI / 2 * 0.96);
    else if (dazed) ctx.rotate(Math.sin(time / 130) * 0.1);
    else if (walk) ctx.translate(0, -Math.abs(Math.sin(time / 110 + b.id)) * 1.6);
    if (st === 'ow') ctx.scale(1.04, 0.93);
    if (st === 'dead') ctx.globalAlpha = 0.6;
    else if (hurtFlash) ctx.globalAlpha = 0.74;
    ctx.scale(dir, 1);
    ctx.drawImage(spr[team][RendererArt.poseFor(st)], -RendererArt.SPR_OX, -RendererArt.SPR_OY, RendererArt.SPR_W, RendererArt.SPR_H);
    ctx.restore();

    if (dazed) {
      ctx.fillStyle = '#ffd23f';
      for (let i = 0; i < 3; i++) {
        const a = time / 160 + i * 2.094;
        RendererArt.drawStar(ctx, b.x + Math.cos(a) * 9, b.y - 43 + Math.sin(a) * 3, 2.8);
      }
    }
  }

  static drawPowerMeter(ctx, b) {
    const w = 5, gap = 1.5, total = MAX_POWER * (w + gap) - gap;
    const x0 = b.x - total / 2, y0 = b.y - 52;
    ctx.fillStyle = 'rgba(15,38,64,0.82)';
    RendererArt.rrect(ctx, x0 - 3.5, y0 - 3.5, total + 7, 12, 5); ctx.fill();
    for (let i = 0; i < MAX_POWER; i++) {
      const t = i / (MAX_POWER - 1);
      ctx.fillStyle = i < b.power
        ? `hsl(${Math.round(125 - 125 * t)}, 85%, ${54 - 6 * t}%)`
        : 'rgba(255,255,255,0.18)';
      RendererArt.rrect(ctx, x0 + i * (w + gap), y0, w, 5, 1.6); ctx.fill();
    }
  }

  static drawBall(ctx, ball) {
    RendererArt.softShadow(ctx, ball.x, ball.y + HAND_HEIGHT, 7, 0.3);
    RendererArt.snowball(ctx, ball.x, ball.y, 4.4);
  }

  static drawBackground(ctx) {
    // светлое поле с мягкой голубой виньеткой по краям
    const g = ctx.createRadialGradient(STAGE_W * 0.5, STAGE_H * 0.52, 20, STAGE_W * 0.5, STAGE_H * 0.5, STAGE_W * 0.62);
    g.addColorStop(0, '#ffffff');
    g.addColorStop(0.55, '#f6fbff');
    g.addColorStop(0.82, '#e1edf8');
    g.addColorStop(1, '#bfd5ec');
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, STAGE_W, STAGE_H);

    // лёгкие сугробы: широкие едва заметные тени
    for (let i = 0; i < 20; i++) {
      const x = RendererArt.hash(i * 5 + 1) * STAGE_W, y = 40 + RendererArt.hash(i * 5 + 2) * (STAGE_H - 60);
      const rx = 80 + RendererArt.hash(i * 5 + 3) * 120, ry = rx * 0.22;
      const gg = ctx.createRadialGradient(x, y, 2, x, y, rx);
      gg.addColorStop(0, 'rgba(150,185,225,0.16)');
      gg.addColorStop(1, 'rgba(150,185,225,0)');
      ctx.save();
      ctx.translate(x, y);
      ctx.scale(1, ry / rx);
      ctx.translate(-x, -y);
      ctx.fillStyle = gg;
      ctx.beginPath(); ctx.arc(x, y, rx, 0, Math.PI * 2); ctx.fill();
      ctx.restore();
    }

    // снежные искорки
    for (let i = 0; i < 640; i++) {
      const x = RendererArt.hash(i * 3 + 100) * STAGE_W, y = RendererArt.hash(i * 3 + 101) * STAGE_H;
      ctx.fillStyle = RendererArt.hash(i * 3 + 102) > 0.5 ? 'rgba(255,255,255,0.95)' : 'rgba(150,185,225,0.3)';
      ctx.fillRect(x, y, 1.5, 1.5);
    }

    // едва заметная снежная кромка вдоль границы сторон
    const x1 = 0, y1 = STAGE_H, x2 = STAGE_W, y2 = STAGE_H - STAGE_W / 2;
    ctx.lineCap = 'round';
    ctx.strokeStyle = 'rgba(140,178,222,0.16)';
    ctx.lineWidth = 16;
    ctx.beginPath(); ctx.moveTo(x1, y1 + 4); ctx.lineTo(x2, y2 + 4); ctx.stroke();
    ctx.strokeStyle = 'rgba(255,255,255,0.95)';
    ctx.lineWidth = 4;
    ctx.setLineDash([14, 12]);
    ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
    ctx.setLineDash([]);
  }
}
