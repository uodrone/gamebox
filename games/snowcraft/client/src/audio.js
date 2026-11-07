// Звуки синтезируются Web Audio API: файлов нет. Контекст создаётся после первого действия игрока.

export class Sfx {
  constructor(enabled = true) {
    this.enabled = enabled;
    this.ctx = null;
    this.noise = null;
    this.last = {};
  }

  unlock() {
    if (!this.ctx) {
      const AC = typeof window !== 'undefined' && (window.AudioContext || window.webkitAudioContext);
      if (!AC) return;
      try {
        this.ctx = new AC();
      } catch (e) {
        return;
      }
      const len = this.ctx.sampleRate;
      this.noise = this.ctx.createBuffer(1, len, this.ctx.sampleRate);
      const d = this.noise.getChannelData(0);
      for (let i = 0; i < len; i++) d[i] = Math.random() * 2 - 1;
    }
    if (this.ctx.state === 'suspended') this.ctx.resume();
  }

  setEnabled(v) {
    this.enabled = v;
  }

  _tone(type, f0, f1, dur, vol, delay = 0) {
    const c = this.ctx, t = c.currentTime + delay;
    const o = c.createOscillator(), g = c.createGain();
    o.type = type;
    o.frequency.setValueAtTime(f0, t);
    if (f1 !== f0) o.frequency.exponentialRampToValueAtTime(Math.max(1, f1), t + dur);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(vol, t + 0.012);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    o.connect(g);
    g.connect(c.destination);
    o.start(t);
    o.stop(t + dur + 0.03);
  }

  _noise(dur, vol, f0, f1, type = 'bandpass', delay = 0) {
    const c = this.ctx, t = c.currentTime + delay;
    const s = c.createBufferSource();
    s.buffer = this.noise;
    const f = c.createBiquadFilter();
    f.type = type;
    f.frequency.setValueAtTime(f0, t);
    f.frequency.exponentialRampToValueAtTime(Math.max(20, f1), t + dur);
    const g = c.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(vol, t + 0.015);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    s.connect(f);
    f.connect(g);
    g.connect(c.destination);
    s.start(t);
    s.stop(t + dur + 0.03);
  }

  play(name) {
    if (!this.enabled || !this.ctx) return;
    const now = this.ctx.currentTime;
    if (this.last[name] !== undefined && now - this.last[name] < 0.04) return;
    this.last[name] = now;
    switch (name) {
      case 'throw': this._noise(0.18, 0.22, 500, 2200); break;
      case 'splat': this._noise(0.09, 0.1, 1400, 500, 'lowpass'); break;
      case 'hit':
        this._tone('sine', 260, 90, 0.16, 0.45);
        this._noise(0.09, 0.25, 1100, 400, 'lowpass');
        break;
      case 'thud':
        this._tone('sine', 150, 70, 0.12, 0.28);
        this._noise(0.07, 0.12, 900, 300, 'lowpass');
        break;
      case 'down': this._tone('triangle', 520, 160, 0.32, 0.38); break;
      case 'click': this._tone('square', 620, 620, 0.05, 0.1); break;
      case 'win':
        [523, 659, 784, 1047].forEach((f, i) => this._tone('triangle', f, f, 0.16, 0.3, i * 0.11));
        break;
      case 'lose':
        [392, 330, 262, 220].forEach((f, i) => this._tone('triangle', f, f * 0.98, 0.24, 0.3, i * 0.17));
        break;
      default:
    }
  }
}
