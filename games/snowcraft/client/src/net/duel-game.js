// Сетевая дуэль SnowCraft: сервер авторитетный, клиент отправляет ввод и рисует интерполированные снапшоты.
// Свой перетаскиваемый мальчик предсказывается локально (позиция и сила), чтобы управление не «плыло» от задержки.
import {
  STAGE_W, STAGE_H, UI_BASE_W, PLAYER_HITS_TO_FALL, CHARGE_TICKS, MAX_POWER, TICKS_PER_SEC, DUEL_WINS_TO_MATCH,
} from '../config.js';
import { SnowCraftSim } from '../sim.js';
import { Renderer } from '../renderer.js';
import { Effects } from '../effects.js';
import { Sfx } from '../audio.js';
import { GameUI } from '../ui.js';
import { NetClient } from './net-client.js';
import { NetProtocol } from './net-protocol.js';
import { SnapshotDecoder } from './snapshot-decoder.js';
import { SnapshotBuffer } from './snapshot-buffer.js';
import { DuelText } from './duel-text.js';

export class SnowCraftDuelGame {
  static MOVE_SEND_MS = 33;
  static MAX_DPR = 2;
  static MAX_PX = 1800;

  /**
   * @param {HTMLElement} host контейнер
   * @param {{ wsUrl: string, graceSeconds?: number, sound?: boolean, onEvent?: (e: object) => void, WebSocketImpl?: typeof WebSocket }} options
   */
  constructor(host, options) {
    this.host = host;
    this.opts = { sound: true, graceSeconds: 30, ...options };
    this.root = host.shadowRoot || host.attachShadow({ mode: 'open' });
    this.sfx = new Sfx(this.opts.sound !== false);
    this.ui = new GameUI(this.root, {
      soundOn: this.sfx.enabled,
      onPause: () => {},
      onSound: () => this.toggleSound(),
      roundTotal: 0,
      scoreLabel: DuelText.seriesLabel,
    });
    this.ui.setPaused(true); // сетевой матч не ставится на паузу
    this.canvas = this.ui.canvas;
    this.ctx = this.canvas.getContext('2d');
    this.renderer = new Renderer();
    this.fx = new Effects();
    this.buffer = new SnapshotBuffer(TICKS_PER_SEC);
    this.view = new SnowCraftSim(1, { mode: 'duel' }); // контейнер состояния для рендера и pickBoy
    this.state = 'connecting'; // connecting | lobby | countdown | playing | over | failed
    this.seat = -1;
    this.side = 'p';
    this.lobby = null;
    this.ready = false;
    this.drag = null;
    this.lastPhase = 'idle';
    this.lastRound = 0;
    this.lastFrame = 0;
    this.destroyed = false;
    this.lostBanner = false;

    this.canvas.width = STAGE_W;
    this.canvas.height = STAGE_H;
    this.renderer.setSize(STAGE_W, STAGE_H);
    this.bindInput();
    this.resize();
    this.ui.setHud({ round: 1, score: '0 : 0', foes: 3, boys: [2, 2, 2] });
    this.ui.showScreen({ title: DuelText.connecting, lines: [], button: DuelText.toMenu, onClick: () => this.exit() });

    this.snapshots = new SnapshotDecoder();
    this.net = new NetClient(this.opts.wsUrl, { graceMs: this.opts.graceSeconds * 1000, WebSocketImpl: this.opts.WebSocketImpl });
    this.bindNet();
    this.net.connect();
    this.frame = this.frame.bind(this);
    this.raf = requestAnimationFrame(this.frame);
  }

  /* ---------- сеть ---------- */

  bindNet() {
    this.net
      .on('welcome', (d) => {
        this.seat = d.seat;
        this.side = d.seat === 0 ? 'p' : 'e';
        if (d.status === 'running') this.state = 'playing';
      })
      .on('hello', (d) => { this.side = d.side; })
      .on('lobby', (d) => {
        this.lobby = d;
        if (this.opts.autoReady && !this.ready && !this.autoReadySent) {
          // быстрая игра: соперник уже выбран, отдельное «Готов» не нужно
          this.autoReadySent = true;
          this.ready = true;
          this.net.send('ready', true);
        }
        if (this.state === 'connecting' || this.state === 'lobby' || this.state === 'countdown') {
          if (d.status !== 'countdown' && this.state === 'countdown') this.state = 'lobby';
          if (this.state === 'connecting') this.state = 'lobby';
          if (this.state === 'lobby') this.showLobby();
        }
      })
      .on('countdown', () => {
        this.state = 'countdown';
        this.ui.hideScreen();
        this.ui.showBanner(DuelText.countdown, DuelText.countdownSub);
        this.sfx.play('click');
      })
      .on('start', () => {
        this.state = 'playing';
        this.ui.hideScreen();
        this.ui.hideBanner();
        this.emit('matchStart', { seat: this.seat, side: this.side });
      })
      .on('snap', (d) => this.buffer.push(this.snapshots.decode(d), performance.now()))
      .on('end', (d) => this.onEnd(d))
      .on('err', (d) => this.fail(d && d.code))
      .on('bye', (d) => { if (this.state !== 'over') this.fail(d && d.code); })
      .on('lost', () => {
        this.lostBanner = true;
        this.ui.showBanner(DuelText.lostLink, DuelText.reconnecting);
      })
      .on('open', () => {
        if (this.lostBanner) this.ui.hideBanner();
        this.lostBanner = false;
      })
      .on('gone', (d) => { if (this.state !== 'over') this.fail(d && d.code); });
  }

  emit(type, data = {}) {
    if (typeof this.opts.onEvent === 'function') {
      try { this.opts.onEvent({ type, ...data }); } catch (err) { /* обработчик страницы не должен ломать игру */ }
    }
  }

  showLobby() {
    const players = (this.lobby && this.lobby.players) || [];
    const full = players.length > 0 && players.every((p) => p.nick);
    const lines = [
      DuelText.rules,
      this.side === 'p' ? DuelText.youAreRed : DuelText.youAreGreen,
      ...players.map((p) => DuelText.player(p, p.seat === this.seat)),
    ];
    if (!full) lines.push(DuelText.waitingOpponent);
    else if (this.ready) lines.push(DuelText.waitReady);
    this.ui.showScreen({
      title: DuelText.lobbyTitle,
      lines,
      button: this.ready ? DuelText.notReady : DuelText.ready,
      onClick: () => {
        this.sfx.unlock();
        this.sfx.play('click');
        this.ready = !this.ready;
        this.net.send('ready', this.ready);
        this.showLobby();
      },
    });
  }

  onEnd(d) {
    this.state = 'over';
    this.cancelDrag();
    const latest = this.buffer.latest;
    const wins = latest ? latest.wins : { p: 0, e: 0 };
    const my = this.side === 'p' ? wins.p : wins.e;
    const their = this.side === 'p' ? wins.e : wins.p;
    const won = d.winnerSeat === this.seat;
    const forfeit = d.winnerSeat != null && my < DUEL_WINS_TO_MATCH && their < DUEL_WINS_TO_MATCH;
    this.sfx.play(won ? 'win' : 'lose');
    this.ui.hideBanner();
    this.ui.showScreen({
      festive: won,
      title: d.winnerSeat == null ? DuelText.draw : won ? DuelText.won : DuelText.lost,
      lines: forfeit && won ? [DuelText.forfeit] : [],
      stats: [DuelText.series(my, their)],
      button: DuelText.toMenu,
      onClick: () => this.exit(),
    });
    this.emit('matchEnd', { won, draw: d.winnerSeat == null, wins: { my, their } });
  }

  fail(code) {
    if (this.destroyed || this.state === 'failed') return;
    this.state = 'failed';
    this.cancelDrag();
    this.ui.hideBanner();
    this.ui.showScreen({ title: DuelText.failed, lines: [NetProtocol.errorText(code || 'network')], button: DuelText.toMenu, onClick: () => this.exit() });
    this.emit('error', { code: code || 'network' });
  }

  exit() {
    if (this.state !== 'over' && this.state !== 'failed') this.net.leave();
    else this.net.close();
    this.emit('exit');
  }

  toggleSound() {
    this.sfx.setEnabled(!this.sfx.enabled);
    this.sfx.unlock();
    this.ui.setSound(this.sfx.enabled);
  }

  /* ---------- ввод ---------- */

  bindInput() {
    const c = this.canvas;
    this.h = {
      down: (e) => this.onDown(e),
      move: (e) => this.onMove(e),
      up: (e) => this.onUp(e),
      cancel: () => this.cancelDrag(),
      menu: (e) => e.preventDefault(),
      resize: () => this.resize(),
    };
    c.addEventListener('pointerdown', this.h.down);
    c.addEventListener('pointermove', this.h.move);
    c.addEventListener('pointerup', this.h.up);
    c.addEventListener('pointercancel', this.h.cancel);
    c.addEventListener('contextmenu', this.h.menu);
    window.addEventListener('resize', this.h.resize);
    if (typeof ResizeObserver !== 'undefined') {
      this.ro = new ResizeObserver(() => this.resize());
      this.ro.observe(this.host);
    }
  }

  toStage(e) {
    const r = this.canvas.getBoundingClientRect();
    return {
      x: ((e.clientX - r.left) * STAGE_W) / (r.width || STAGE_W),
      y: ((e.clientY - r.top) * STAGE_H) / (r.height || STAGE_H),
    };
  }

  myBoys() {
    return this.view.boysOf(this.side);
  }

  onDown(e) {
    if (this.state !== 'playing' || this.drag || this.view.phase !== 'playing') return;
    if (e.button !== undefined && e.button !== 0) return;
    const p = this.toStage(e);
    const idx = this.view.pickBoy(p.x, p.y, this.side);
    if (idx < 0) return;
    const b = this.myBoys()[idx];
    this.drag = { idx, id: e.pointerId, offX: b.x - p.x, offY: b.y - p.y, x: b.x, y: b.y, at: performance.now(), sentAt: 0 };
    this.net.send('in', [NetProtocol.CMD.grab, idx, Math.round(b.x), Math.round(b.y)]);
    try { this.canvas.setPointerCapture(e.pointerId); } catch (err) { /* не критично */ }
    this.canvas.classList.add('is-drag');
    this.sfx.unlock();
    if (e.cancelable) e.preventDefault();
  }

  onMove(e) {
    if (!this.drag) {
      if (this.state === 'playing') {
        const p = this.toStage(e);
        this.canvas.classList.toggle('can-grab', this.view.pickBoy(p.x, p.y, this.side) >= 0);
      }
      return;
    }
    if (e.pointerId !== undefined && this.drag.id !== undefined && e.pointerId !== this.drag.id) return;
    const p = this.toStage(e);
    this.drag.x = Math.round(p.x + this.drag.offX);
    this.drag.y = Math.round(p.y + this.drag.offY);
    const now = performance.now();
    if (now - this.drag.sentAt >= SnowCraftDuelGame.MOVE_SEND_MS) this.sendMove(now);
    else this.drag.pending = true;
  }

  sendMove(now) {
    this.drag.sentAt = now;
    this.drag.pending = false;
    this.net.send('in', [NetProtocol.CMD.move, this.drag.idx, this.drag.x, this.drag.y]);
  }

  onUp(e) {
    if (!this.drag) return;
    if (e.pointerId !== undefined && this.drag.id !== undefined && e.pointerId !== this.drag.id) return;
    if (this.drag.pending) this.sendMove(performance.now());
    this.net.send('in', [NetProtocol.CMD.release, this.drag.idx, 0, 0]);
    this.drag = null;
    this.canvas.classList.remove('is-drag');
    try { this.canvas.releasePointerCapture(e.pointerId); } catch (err) { /* не критично */ }
  }

  cancelDrag() {
    if (!this.drag) return;
    this.net.send('in', [NetProtocol.CMD.cancel, this.drag.idx, 0, 0]);
    this.drag = null;
    this.canvas.classList.remove('is-drag');
  }

  /* ---------- кадр ---------- */

  resize() {
    if (this.destroyed) return;
    const w = this.host.getBoundingClientRect().width || this.host.clientWidth;
    if (!w || w < 20) return;
    const dpr = Math.min((typeof window !== 'undefined' && window.devicePixelRatio) || 1, SnowCraftDuelGame.MAX_DPR);
    const pw = Math.min(SnowCraftDuelGame.MAX_PX, Math.round(w * dpr));
    const ph = Math.round((pw * STAGE_H) / STAGE_W);
    if (this.canvas.width !== pw || this.canvas.height !== ph) {
      this.canvas.width = pw;
      this.canvas.height = ph;
      this.renderer.setSize(pw, ph);
    }
    this.ui.setScale(w / UI_BASE_W);
  }

  /** Перенести интерполированный снапшот в контейнер view и наложить локальное предсказание. */
  applyView(s, now) {
    const v = this.view;
    v.phase = s.phase;
    v.round = s.round;
    v.wins = s.wins;
    v.player = s.player;
    v.enemies = s.enemies;
    v.balls = s.balls;
    v.obstacles = s.obstacles;
    if (this.drag) {
      const boys = this.myBoys();
      const real = boys[this.drag.idx];
      if (!real || ['dazed', 'dead'].includes(real.state) || s.phase !== 'playing') {
        this.drag = null; // в мальчика попали или раунд кончился
        this.canvas.classList.remove('is-drag');
        return;
      }
      const predicted = { ...real, state: 'charging' };
      v.moveBoy(this.side, predicted, this.drag.x, this.drag.y);
      const ticks = ((now - this.drag.at) * TICKS_PER_SEC) / 1000;
      predicted.power = Math.min(MAX_POWER, Math.floor(ticks / CHARGE_TICKS));
      const list = boys.slice();
      list[this.drag.idx] = predicted;
      if (this.side === 'p') v.player = list; else v.enemies = list;
    }
  }

  onPhase(s) {
    if (s.phase === this.lastPhase && s.round === this.lastRound) return;
    const my = this.side === 'p' ? s.wins.p : s.wins.e;
    const their = this.side === 'p' ? s.wins.e : s.wins.p;
    if (s.phase === 'roundWon') {
      const title = s.winner == null ? DuelText.roundDraw(s.round) : s.winner === this.side ? DuelText.roundYours(s.round) : DuelText.roundTheirs(s.round);
      this.ui.showBanner(title, DuelText.nextRound(`${my} : ${their}`));
      this.sfx.play(s.winner === this.side ? 'win' : 'lose');
      this.cancelDrag();
    } else if (s.phase === 'playing' && this.lastPhase === 'roundWon') {
      this.ui.hideBanner();
      this.fx.clear();
    }
    this.lastPhase = s.phase;
    this.lastRound = s.round;
  }

  hud(s) {
    const mine = this.side === 'p' ? s.player : s.enemies;
    const theirs = this.side === 'p' ? s.enemies : s.player;
    const my = this.side === 'p' ? s.wins.p : s.wins.e;
    const their = this.side === 'p' ? s.wins.e : s.wins.p;
    this.ui.setHud({
      round: s.round || 1,
      score: `${my} : ${their}`,
      foes: theirs.filter((b) => b.state !== 'dead').length,
      boys: mine.map((b) => (b.state === 'dead' ? 0 : PLAYER_HITS_TO_FALL - b.hits)),
    });
  }

  playEvents(events) {
    if (!events.length) return;
    this.fx.handle(events);
    for (const e of events) {
      switch (e.type) {
        case 'throw': this.sfx.play('throw'); break;
        case 'hit': this.sfx.play('hit'); break;
        case 'down': this.sfx.play('down'); break;
        case 'splat': this.sfx.play('splat'); break;
        case 'blocked': this.sfx.play('thud'); break;
        default:
      }
    }
  }

  frame(now) {
    if (this.destroyed) return;
    this.raf = requestAnimationFrame(this.frame);
    const dt = this.lastFrame ? Math.min(100, now - this.lastFrame) : 0;
    this.lastFrame = now;
    const s = this.buffer.sample(now);
    if (s) {
      this.applyView(s, now);
      this.onPhase(s);
      this.hud(s);
      this.playEvents(this.buffer.takeEvents(now));
    }
    this.fx.update(dt);
    this.renderer.draw(this.ctx, s ? this.view : null, this.fx, now);
  }

  destroy() {
    if (this.destroyed) return;
    this.destroyed = true;
    cancelAnimationFrame(this.raf);
    // страница убрала игру (кнопка «Меню», новый режим): это уход из комнаты, а не обрыв связи —
    // сервер сразу освобождает место, а комнату создателя закрывает. Закрытая вкладка — обрыв: ждём grace.
    if (this.state !== 'over' && this.state !== 'failed') this.net.leave();
    else this.net.close();
    const c = this.canvas;
    c.removeEventListener('pointerdown', this.h.down);
    c.removeEventListener('pointermove', this.h.move);
    c.removeEventListener('pointerup', this.h.up);
    c.removeEventListener('pointercancel', this.h.cancel);
    c.removeEventListener('contextmenu', this.h.menu);
    window.removeEventListener('resize', this.h.resize);
    if (this.ro) this.ro.disconnect();
    if (this.sfx.ctx && this.sfx.ctx.close) this.sfx.ctx.close();
    this.ui.destroy();
  }
}
