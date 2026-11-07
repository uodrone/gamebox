// Контроллер: игровой цикл, ввод, экраны, звук. Склеивает симуляцию, отрисовку и интерфейс.
import {
  STAGE_W, STAGE_H, TICKS_PER_SEC, PLAYER_HITS_TO_FALL, UI_BASE_W,
} from './config.js';
import { SnowCraftSim } from './sim.js';
import { Renderer } from './renderer.js';
import { Effects } from './effects.js';
import { Sfx } from './audio.js';
import { GameUI } from './ui.js';
import { GameText } from './strings.js';
import { NewYearSeason } from './season.js';

const STEP_MS = 1000 / TICKS_PER_SEC;
const BANNER_TICKS = 110; // около 1,8 с
const END_TICKS = 70;     // пауза перед экраном конца игры
const MAX_DPR = 2;
const MAX_PX = 1800;
const MAX_STEPS_PER_FRAME = 6;

export class SnowCraftGame {
  static SIM_VERSION = 2;

  constructor(host, options = {}) {
    this.host = host;
    this.opts = { sound: true, seed: null, ...options };
    this.root = host.shadowRoot || host.attachShadow({ mode: 'open' });
    this.sfx = new Sfx(this.opts.sound !== false);
    this.ui = new GameUI(this.root, {
      soundOn: this.sfx.enabled,
      onPause: () => this.pause(),
      onSound: () => this._toggleSound(),
    });
    this.canvas = this.ui.canvas;
    this.ctx = this.canvas.getContext('2d');
    this.renderer = new Renderer();
    this.fx = new Effects();

    this.state = 'menu'; // menu | playing | banner | ending | paused | over
    this.resumeState = 'playing';
    this.drag = null;
    this.acc = 0;
    this.last = 0;
    this.phaseTicks = 0;
    this.raf = 0;
    this.destroyed = false;

    this.canvas.width = STAGE_W;
    this.canvas.height = STAGE_H;
    this.renderer.setSize(this.canvas.width, this.canvas.height);

    this.game = this._newGame();
    this._frame = this._frame.bind(this);
    this._bind();
    this._resize();
    this._hud();
    this._showStart();
    this.raf = requestAnimationFrame(this._frame);
  }

  _newGame() {
    const seed = this.opts.seed != null ? this.opts.seed >>> 0 : (Math.random() * 4294967296) >>> 0;
    const g = new SnowCraftSim(seed);
    g.startRound(1);
    g.consumeEvents();
    return g;
  }

  /* ---------- подписки ---------- */

  _bind() {
    const c = this.canvas;
    this._h = {
      down: (e) => this._down(e),
      move: (e) => this._move(e),
      up: (e) => this._up(e),
      cancel: () => this._cancelDrag(),
      menu: (e) => e.preventDefault(),
      vis: () => { if (document.hidden) this.pause(); },
      blur: () => this.pause(),
      resize: () => this._resize(),
    };
    c.addEventListener('pointerdown', this._h.down);
    c.addEventListener('pointermove', this._h.move);
    c.addEventListener('pointerup', this._h.up);
    c.addEventListener('pointercancel', this._h.cancel);
    c.addEventListener('contextmenu', this._h.menu);
    document.addEventListener('visibilitychange', this._h.vis);
    window.addEventListener('blur', this._h.blur);
    window.addEventListener('resize', this._h.resize);
    if (typeof ResizeObserver !== 'undefined') {
      this.ro = new ResizeObserver(() => this._resize());
      this.ro.observe(this.host);
    }
    if (typeof IntersectionObserver !== 'undefined') {
      this.io = new IntersectionObserver((entries) => {
        for (const en of entries) if (!en.isIntersecting) this.pause();
      }, { threshold: 0.2 });
      this.io.observe(this.host);
    }
  }

  destroy() {
    if (this.destroyed) return;
    this.destroyed = true;
    cancelAnimationFrame(this.raf);
    const c = this.canvas;
    c.removeEventListener('pointerdown', this._h.down);
    c.removeEventListener('pointermove', this._h.move);
    c.removeEventListener('pointerup', this._h.up);
    c.removeEventListener('pointercancel', this._h.cancel);
    c.removeEventListener('contextmenu', this._h.menu);
    document.removeEventListener('visibilitychange', this._h.vis);
    window.removeEventListener('blur', this._h.blur);
    window.removeEventListener('resize', this._h.resize);
    if (this.ro) this.ro.disconnect();
    if (this.io) this.io.disconnect();
    if (this.sfx.ctx && this.sfx.ctx.close) this.sfx.ctx.close();
    this.ui.destroy();
  }

  /* ---------- размер ---------- */

  _resize() {
    if (this.destroyed) return;
    const w = this.host.getBoundingClientRect().width || this.host.clientWidth;
    if (!w || w < 20) return;
    const dpr = Math.min((typeof window !== 'undefined' && window.devicePixelRatio) || 1, MAX_DPR);
    const pw = Math.min(MAX_PX, Math.round(w * dpr));
    const ph = Math.round((pw * STAGE_H) / STAGE_W);
    if (this.canvas.width !== pw || this.canvas.height !== ph) {
      this.canvas.width = pw;
      this.canvas.height = ph;
      this.renderer.setSize(pw, ph);
    }
    this.ui.setScale(w / UI_BASE_W);
  }

  /* ---------- ввод ---------- */

  _toStage(e) {
    const r = this.canvas.getBoundingClientRect();
    return {
      x: ((e.clientX - r.left) * STAGE_W) / (r.width || STAGE_W),
      y: ((e.clientY - r.top) * STAGE_H) / (r.height || STAGE_H),
    };
  }

  _down(e) {
    if (this.state !== 'playing' || this.drag) return;
    if (e.button !== undefined && e.button !== 0) return;
    const p = this._toStage(e);
    const idx = this.game.pickPlayerBoy(p.x, p.y);
    if (idx < 0) return;
    const b = this.game.player[idx];
    this.drag = { idx, id: e.pointerId, offX: b.x - p.x, offY: b.y - p.y };
    this.game.queueInput({ type: 'grab', index: idx, x: b.x, y: b.y });
    try { this.canvas.setPointerCapture(e.pointerId); } catch (err) { /* не критично */ }
    this.canvas.classList.add('is-drag');
    this.sfx.unlock();
    if (e.cancelable) e.preventDefault();
  }

  _move(e) {
    if (!this.drag) {
      if (this.state === 'playing') {
        const p = this._toStage(e);
        this.canvas.classList.toggle('can-grab', this.game.pickPlayerBoy(p.x, p.y) >= 0);
      }
      return;
    }
    if (e.pointerId !== undefined && this.drag.id !== undefined && e.pointerId !== this.drag.id) return;
    const p = this._toStage(e);
    this.game.queueInput({ type: 'move', index: this.drag.idx, x: p.x + this.drag.offX, y: p.y + this.drag.offY });
  }

  _up(e) {
    if (!this.drag) return;
    if (e.pointerId !== undefined && this.drag.id !== undefined && e.pointerId !== this.drag.id) return;
    this.game.queueInput({ type: 'release', index: this.drag.idx });
    this.drag = null;
    this.canvas.classList.remove('is-drag');
    try { this.canvas.releasePointerCapture(e.pointerId); } catch (err) { /* не критично */ }
  }

  /** Мальчик, которого тащили, получил попадание или команда grab не прошла: отпускаем. */
  _dropStaleDrag() {
    if (!this.drag) return;
    const b = this.game.player[this.drag.idx];
    if (b && b.state !== 'charging') {
      this.drag = null;
      this.canvas.classList.remove('is-drag');
    }
  }

  /** Запись последнего прогона: seed и лог ввода, по которым сервер перепроверяет результат. */
  getRunRecord() {
    const g = this.game;
    return {
      game: 'snowcraft', mode: 'solo', version: SnowCraftGame.SIM_VERSION,
      seed: g.seed, endTick: g.tick, score: g.score, round: g.round, phase: g.phase,
      log: g.log.map((row) => row.slice()),
    };
  }

  _emit(type, data = {}) {
    if (typeof this.opts.onEvent === 'function') {
      try { this.opts.onEvent({ type, ...data }); } catch (err) { /* обработчик страницы не должен ломать игру */ }
    }
  }

  _cancelDrag() {
    if (!this.drag) return;
    this.game.queueInput({ type: 'cancel', index: this.drag.idx });
    this.drag = null;
    this.canvas.classList.remove('is-drag');
  }

  /* ---------- экраны и состояния ---------- */

  /** Новогодний сезон по дате устройства (или по настройке date). */
  _mood() {
    return NewYearSeason.mood(this.opts.date ? NewYearSeason.parseDate(this.opts.date) : new Date());
  }

  _showStart() {
    this.ui.showScreen({
      festive: true,
      ...GameText.startContent(this._mood()),
      button: GameText.play,
      onClick: () => { this.sfx.unlock(); this.sfx.play('click'); this.restart(); },
    });
  }

  restart() {
    this._cancelDrag();
    this.game = this._newGame();
    this.fx.clear();
    this.acc = 0;
    this.state = 'playing';
    this.ui.hideScreen();
    this.ui.hideBanner();
    this.ui.setPaused(false);
    this._hud();
  }

  pause() {
    if (this.destroyed) return;
    if (this.state !== 'playing' && this.state !== 'banner' && this.state !== 'ending') return;
    this._cancelDrag();
    this.resumeState = this.state;
    this.state = 'paused';
    this.ui.setPaused(true);
    this.ui.showScreen({ title: GameText.paused, button: GameText.resume, onClick: () => this.resume() });
  }

  resume() {
    if (this.state !== 'paused') return;
    this.state = this.resumeState;
    this.acc = 0;
    this.last = 0;
    this.ui.hideScreen();
    this.ui.setPaused(false);
    this.sfx.unlock();
  }

  _toggleSound() {
    this.sfx.setEnabled(!this.sfx.enabled);
    this.sfx.unlock();
    this.ui.setSound(this.sfx.enabled);
    this.sfx.play('click');
  }

  _showOver(won) {
    this.state = 'over';
    const g = this.game;
    this._emit('gameOver', { won, score: g.score, round: g.round, run: this.getRunRecord() });
    this.ui.showScreen({
      festive: true,
      ...GameText.endContent({ won, mood: this._mood(), round: g.round, score: g.score }),
      button: GameText.again,
      onClick: () => { this.sfx.play('click'); this.restart(); },
    });
  }

  /* ---------- цикл ---------- */

  _hud() {
    const g = this.game;
    this.ui.setHud({
      round: g.round || 1,
      score: g.score,
      foes: g.remainingEnemies(),
      boys: g.player.map((p) => (p.state === 'dead' ? 0 : PLAYER_HITS_TO_FALL - p.hits)),
    });
  }

  _events(evs) {
    if (!evs.length) return;
    this.fx.handle(evs);
    for (const e of evs) {
      switch (e.type) {
        case 'throw': this.sfx.play('throw'); break;
        case 'hit': this.sfx.play('hit'); break;
        case 'down': this.sfx.play('down'); break;
        case 'splat': this.sfx.play('splat'); break;
        case 'blocked': this.sfx.play('thud'); break;
        case 'roundWon': case 'won': this.sfx.play('win'); break;
        case 'lost': this.sfx.play('lose'); break;
        default:
      }
    }
  }

  _tick() {
    const g = this.game;
    if (this.state === 'playing') {
      g.step();
      this._events(g.consumeEvents());
      this._dropStaleDrag();
      this._hud();
      if (g.phase === 'roundWon') {
        this._cancelDrag();
        this.state = 'banner';
        this.phaseTicks = BANNER_TICKS;
        this.ui.showBanner(GameText.roundWon(g.round), GameText.roundNext(SnowCraftSim.enemiesForRound(g.round + 1)));
      } else if (g.phase === 'lost' || g.phase === 'won') {
        this._cancelDrag();
        this.state = 'ending';
        this.phaseTicks = END_TICKS;
      }
    } else if (this.state === 'banner') {
      if (--this.phaseTicks <= 0) {
        g.advanceRound();
        this.fx.clear();
        this._events(g.consumeEvents());
        this.ui.hideBanner();
        this.state = 'playing';
        this._hud();
      }
    } else if (this.state === 'ending') {
      if (--this.phaseTicks <= 0) this._showOver(g.phase === 'won');
    }
  }

  _frame(now) {
    if (this.destroyed) return;
    this.raf = requestAnimationFrame(this._frame);
    const dt = this.last ? Math.min(100, now - this.last) : 0;
    this.last = now;
    if (this.state === 'playing' || this.state === 'banner' || this.state === 'ending') {
      this.acc += dt;
      let n = 0;
      while (this.acc >= STEP_MS && n < MAX_STEPS_PER_FRAME) {
        this._tick();
        this.acc -= STEP_MS;
        n++;
      }
      if (n === MAX_STEPS_PER_FRAME) this.acc = 0;
      this.fx.update(dt);
    }
    this.renderer.draw(this.ctx, this.game, this.fx, now);
  }
}

