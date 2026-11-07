// Интерфейс вокруг поля: индикаторы, экраны, баннер. Строится в Shadow DOM, чтобы стили страницы не влияли на игру.
import { GameText } from './strings.js';
import { STAGE_W, STAGE_H, FINAL_ROUND, PLAYER_BOYS, PLAYER_HITS_TO_FALL } from './config.js';

const CSS = `
:host { display: block; position: relative; width: 100%; max-width: 100%; line-height: 1.25; }
* { box-sizing: border-box; }
.sc { --u: 1px; position: relative; width: 100%; aspect-ratio: ${STAGE_W} / ${STAGE_H}; overflow: hidden;
  border-radius: calc(var(--u) * 10); background: #cfe4f7; user-select: none; -webkit-user-select: none;
  font-family: ui-rounded, "SF Pro Rounded", "Segoe UI", system-ui, -apple-system, Roboto, sans-serif; color: #12263f; }
canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; touch-action: none; cursor: default; }
canvas.can-grab { cursor: grab; }
canvas.is-drag { cursor: grabbing; }
.hud { position: absolute; left: 0; right: 0; top: 0; display: flex; align-items: flex-start; justify-content: space-between;
  gap: calc(var(--u) * 6); padding: calc(var(--u) * 7) calc(var(--u) * 9); pointer-events: none; }
.grp { display: flex; align-items: center; gap: calc(var(--u) * 5); }
.chip { display: flex; align-items: center; gap: calc(var(--u) * 6); background: rgba(14, 34, 56, 0.8); color: #eaf5ff;
  border-radius: calc(var(--u) * 10); padding: calc(var(--u) * 4) calc(var(--u) * 9); font-weight: 700;
  font-size: max(10px, calc(var(--u) * 12)); white-space: nowrap; backdrop-filter: blur(4px); -webkit-backdrop-filter: blur(4px); }
.chip b { font-weight: 800; font-variant-numeric: tabular-nums; }
.chip.score { font-size: max(12px, calc(var(--u) * 15)); }
.boy { display: flex; flex-direction: column; gap: calc(var(--u) * 2); }
.pip { width: max(5px, calc(var(--u) * 8)); height: max(5px, calc(var(--u) * 8)); border-radius: 50%; background: #ff6a62; }
.pip.off { background: rgba(255, 255, 255, 0.22); }
.boy.dead { opacity: 0.4; }
.foe-dot { width: max(7px, calc(var(--u) * 10)); height: max(7px, calc(var(--u) * 10)); border-radius: 50%; background: #3ecf6d; }
.ib { pointer-events: auto; display: grid; place-items: center; width: max(24px, calc(var(--u) * 28)); height: max(24px, calc(var(--u) * 28));
  border: 0; padding: 0; border-radius: calc(var(--u) * 9); background: rgba(14, 34, 56, 0.8); color: #eaf5ff; cursor: pointer; }
.ib:hover { background: rgba(14, 34, 56, 0.95); }
.ib svg { width: 55%; height: 55%; fill: currentColor; }
.ib:focus-visible, .btn:focus-visible { outline: 3px solid #ffd23f; outline-offset: 2px; }
.screen { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; padding: calc(var(--u) * 10);
  background: radial-gradient(ellipse at 50% 38%, rgba(222, 238, 252, 0.55), rgba(14, 34, 56, 0.74)); backdrop-filter: blur(2px); -webkit-backdrop-filter: blur(2px); }
.screen[hidden], .banner[hidden] { display: none; }
.card { background: rgba(247, 251, 255, 0.97); border-radius: calc(var(--u) * 16); padding: calc(var(--u) * 20) calc(var(--u) * 28);
  width: min(100%, calc(var(--u) * 430)); max-height: 100%; overflow: auto; text-align: center;
  box-shadow: 0 calc(var(--u) * 10) calc(var(--u) * 30) rgba(14, 34, 56, 0.35); }
h1 { margin: 0; font-size: max(22px, calc(var(--u) * 38)); font-weight: 800; letter-spacing: -0.02em; line-height: 1.05; }
.card p { margin: calc(var(--u) * 6) 0 0; font-size: max(11px, calc(var(--u) * 13)); color: #3b5675; }
.card p.stat { font-size: max(13px, calc(var(--u) * 16)); font-weight: 700; color: #12263f; }
.btn { margin-top: calc(var(--u) * 14); padding: calc(var(--u) * 9) calc(var(--u) * 28); border: 0; border-radius: 999px;
  background: #d9423b; color: #fff; font: 800 max(13px, calc(var(--u) * 16)) / 1 inherit; font-family: inherit; cursor: pointer;
  box-shadow: 0 calc(var(--u) * 3) 0 #a82e2a; transition: transform 0.08s ease, box-shadow 0.08s ease; }
.btn:hover { transform: translateY(-1px); }
.btn:active { transform: translateY(calc(var(--u) * 2)); box-shadow: 0 calc(var(--u) * 1) 0 #a82e2a; }
.banner { position: absolute; left: 50%; top: 44%; transform: translate(-50%, -50%); pointer-events: none; text-align: center;
  background: rgba(14, 34, 56, 0.88); color: #fff; border-radius: calc(var(--u) * 16); padding: calc(var(--u) * 12) calc(var(--u) * 26); }
.banner strong { display: block; font-size: max(16px, calc(var(--u) * 26)); font-weight: 800; }
.banner span { display: block; margin-top: calc(var(--u) * 3); font-size: max(11px, calc(var(--u) * 13)); color: #bcd8f1; }
/* праздничная карточка: гирлянда сверху и поздравление изящным шрифтом */
.card { position: relative; }
.festive .card { padding-top: calc(var(--u) * 30); }
.festive .card::before { content: ""; position: absolute; left: 0; right: 0; top: 0; height: calc(var(--u) * 20); border-radius: calc(var(--u) * 16) calc(var(--u) * 16) 0 0;
  background:
    radial-gradient(circle at 14px 12px, #e5484d 0 4px, transparent 4.6px),
    radial-gradient(circle at 44px 12px, #f2c14e 0 4px, transparent 4.6px),
    radial-gradient(circle at 74px 12px, #3ecf6d 0 4px, transparent 4.6px),
    radial-gradient(circle at 104px 12px, #4d7cfe 0 4px, transparent 4.6px),
    linear-gradient(#2c6b3f, #2c6b3f) 0 6px / 100% 2px no-repeat;
  background-size: 120px 100%, 120px 100%, 120px 100%, 120px 100%, 100% 100%; background-repeat: repeat-x, repeat-x, repeat-x, repeat-x, no-repeat; }
.greet { margin: calc(var(--u) * 4) 0 0; font-family: "Bodoni MT", Didot, "Playfair Display", Georgia, "Times New Roman", serif;
  font-size: max(20px, calc(var(--u) * 34)); font-weight: 400; color: #5b93bd; letter-spacing: 0.01em; line-height: 1.1; }
.has-greet h1 { font-size: max(16px, calc(var(--u) * 24)); }
.greet + h1 { margin-top: calc(var(--u) * 6); }
@media (prefers-reduced-motion: reduce) { .btn { transition: none; } }
`;

const ICON_PAUSE = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 4h4v16H6zM14 4h4v16h-4z"/></svg>';
const ICON_SND_ON = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 9v6h4l5 4V5L7 9zM15.5 8.5a5 5 0 0 1 0 7l-1.4-1.4a3 3 0 0 0 0-4.2zM18.4 5.6a9 9 0 0 1 0 12.8L17 17a7 7 0 0 0 0-10z"/></svg>';
const ICON_SND_OFF = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 9v6h4l5 4V5L7 9zM16 9.4 17.4 8 19.5 10.1 21.6 8 23 9.4 20.9 11.5 23 13.6 21.6 15 19.5 12.9 17.4 15 16 13.6 18.1 11.5z"/></svg>';


/**
 * Интерфейс игры в Shadow DOM: холст, индикаторы (HUD), экран-карточка и баннер.
 * handlers: onPause, onSound, soundOn; для дуэли — roundTotal (0 — без «/ N») и scoreLabel.
 */
export class GameUI {
  /** Элемент с классом и текстом. */
  static el(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text !== undefined) n.textContent = text;
    return n;
  }

  constructor(root, handlers) {
    const el = GameUI.el;
    this.root = root;
    this.hudKey = '';

    const style = document.createElement('style');
    style.textContent = CSS;

    this.sc = el('div', 'sc');
    this.canvas = el('canvas');
    this.canvas.setAttribute('role', 'img');
    this.canvas.setAttribute('aria-label', GameText.canvasLabel);

    // индикаторы
    const hud = el('div', 'hud');
    const left = el('div', 'grp');
    const roundChip = el('div', 'chip');
    roundChip.append(`${GameText.round} `);
    this.roundNum = el('b', '', '1');
    const total = handlers.roundTotal === undefined ? FINAL_ROUND : handlers.roundTotal; // в дуэли общего числа раундов нет
    roundChip.append(this.roundNum, el('span', '', total ? ` / ${total}` : ''));
    left.append(roundChip);

    const scoreChip = el('div', 'chip score');
    scoreChip.append(`${handlers.scoreLabel || GameText.score} `);
    this.scoreNum = el('b', '', '0');
    scoreChip.append(this.scoreNum);

    const right = el('div', 'grp');
    const boysChip = el('div', 'chip');
    this.boys = [];
    for (let i = 0; i < PLAYER_BOYS; i++) {
      const b = el('div', 'boy');
      const pips = [];
      for (let k = 0; k < PLAYER_HITS_TO_FALL; k++) {
        const p = el('div', 'pip');
        b.append(p);
        pips.push(p);
      }
      boysChip.append(b);
      this.boys.push({ b, pips });
    }
    const foeChip = el('div', 'chip');
    foeChip.title = GameText.foes;
    foeChip.append(el('div', 'foe-dot'));
    this.foeNum = el('b', '', '3');
    foeChip.append(this.foeNum);

    this.pauseBtn = el('button', 'ib');
    this.pauseBtn.type = 'button';
    this.pauseBtn.setAttribute('aria-label', GameText.pauseBtn);
    this.pauseBtn.innerHTML = ICON_PAUSE;
    this.sndBtn = el('button', 'ib');
    this.sndBtn.type = 'button';
    right.append(boysChip, foeChip, this.pauseBtn, this.sndBtn);
    hud.append(left, scoreChip, right);

    // экран-карточка и баннер
    this.screen = el('div', 'screen');
    this.screen.hidden = true;
    this.card = el('div', 'card');
    this.screen.append(this.card);
    this.banner = el('div', 'banner');
    this.banner.hidden = true;
    this.bTitle = el('strong');
    this.bSub = el('span');
    this.banner.append(this.bTitle, this.bSub);

    this.sc.append(this.canvas, hud, this.banner, this.screen);
    root.append(style, this.sc);

    this.pauseBtn.addEventListener('click', () => handlers.onPause());
    this.sndBtn.addEventListener('click', () => handlers.onSound());
    this.setSound(handlers.soundOn);
  }

  setScale(u) {
    this.sc.style.setProperty('--u', `${u}px`);
  }

  setHud(h) {
    const key = `${h.round}|${h.score}|${h.foes}|${h.boys.join(',')}`;
    if (key === this.hudKey) return;
    this.hudKey = key;
    this.roundNum.textContent = String(h.round);
    this.scoreNum.textContent = String(h.score);
    this.foeNum.textContent = String(h.foes);
    this.boys.forEach((x, i) => {
      const lives = h.boys[i];
      x.b.classList.toggle('dead', lives <= 0);
      x.pips.forEach((p, k) => p.classList.toggle('off', k >= lives));
    });
  }

  setSound(on) {
    this.sndBtn.innerHTML = on ? ICON_SND_ON : ICON_SND_OFF;
    this.sndBtn.setAttribute('aria-label', on ? GameText.soundOn : GameText.soundOff);
    this.sndBtn.setAttribute('aria-pressed', String(!on));
  }

  showScreen({ title, greeting, greetingFirst = false, festive = false, lines = [], stats = [], button, onClick }) {
    const el = GameUI.el;
    this.card.replaceChildren();
    this.screen.classList.toggle('festive', festive);
    this.screen.classList.toggle('has-greet', Boolean(greeting));
    if (greeting && greetingFirst) this.card.append(el('p', 'greet', greeting));
    this.card.append(el('h1', '', title));
    if (greeting && !greetingFirst) this.card.append(el('p', 'greet', greeting));
    for (const l of lines) this.card.append(el('p', '', l));
    for (const s of stats) this.card.append(el('p', 'stat', s));
    const btn = el('button', 'btn', button);
    btn.type = 'button';
    btn.addEventListener('click', () => onClick());
    this.card.append(btn);
    this.screen.hidden = false;
    btn.focus({ preventScroll: true });
  }

  hideScreen() {
    this.screen.hidden = true;
  }

  showBanner(title, sub) {
    this.bTitle.textContent = title;
    this.bSub.textContent = sub;
    this.banner.hidden = false;
  }

  hideBanner() {
    this.banner.hidden = true;
  }

  setPaused(on) {
    this.pauseBtn.disabled = on;
  }

  destroy() {
    this.root.replaceChildren();
  }
}
