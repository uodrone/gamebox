// @vitest-environment jsdom
import { describe, it, expect, beforeEach, vi } from 'vitest';

/** Холст jsdom не рисует: подставляем «пустой» контекст, который принимает любые вызовы. */
class FakeCanvasContext {
  static create(canvas) {
    return new Proxy({ canvas }, {
      get(t, k) {
        if (k in t) return t[k];
        if (k === 'createLinearGradient' || k === 'createRadialGradient') return FakeCanvasContext.gradient;
        return FakeCanvasContext.noop;
      },
      set(t, k, v) { t[k] = v; return true; },
    });
  }

  static noop() {}

  static gradient() {
    return { addColorStop: FakeCanvasContext.noop };
  }

  /** Подменяет HTMLCanvasElement.prototype.getContext (this — холст). */
  static getContext() {
    return FakeCanvasContext.create(this);
  }
}

/** Ручной requestAnimationFrame: кадры прокручиваются тестом. */
class FrameLoop {
  static frames = [];
  static now = 0;

  static reset() {
    FrameLoop.frames = [];
    FrameLoop.now = 0;
  }

  static request(cb) {
    FrameLoop.frames.push(cb);
    return FrameLoop.frames.length;
  }

  static cancel() {
    FrameLoop.frames = [];
  }

  static pump(n, ms = 16.7) {
    for (let i = 0; i < n; i++) {
      FrameLoop.now += ms;
      const cbs = FrameLoop.frames;
      FrameLoop.frames = [];
      cbs.forEach((cb) => cb(FrameLoop.now));
    }
  }
}

class TestPage {
  static async load() {
    vi.resetModules();
    return import('../src/index.js');
  }

  static pointer(canvas, type, x, y) {
    canvas.dispatchEvent(new MouseEvent(type, { clientX: x, clientY: y, bubbles: true, button: 0 }));
  }
}

beforeEach(() => {
  document.body.innerHTML = '';
  FrameLoop.reset();
  HTMLCanvasElement.prototype.getContext = FakeCanvasContext.getContext;
  globalThis.requestAnimationFrame = FrameLoop.request;
  globalThis.cancelAnimationFrame = FrameLoop.cancel;
});

describe('подключение к странице', () => {
  it('автоматически подключается к элементу с data-snowcraft и показывает стартовый экран', async () => {
    document.body.innerHTML = '<div id="g" data-snowcraft></div>';
    await TestPage.load();
    const host = document.getElementById('g');
    expect(host.shadowRoot).toBeTruthy();
    expect(host.shadowRoot.querySelector('.screen').hidden).toBe(false);
    expect(host.shadowRoot.querySelector('h1').textContent).toBe('Снежная битва');
  });

  it('мышь: игрок берёт мальчика, тянет, отпускает — снежок летит; игра не падает', async () => {
    document.body.innerHTML = '<div id="g" style="width:592px"></div>';
    const { mount } = await TestPage.load();
    const host = document.getElementById('g');
    host.getBoundingClientRect = () => ({ left: 0, top: 0, width: 592, height: 320 });
    const game = mount(host, { seed: 5 });
    const canvas = host.shadowRoot.querySelector('canvas');
    canvas.getBoundingClientRect = () => ({ left: 0, top: 0, width: 1184, height: 640 });
    host.shadowRoot.querySelector('.btn').click();
    expect(game.state).toBe('playing');
    FrameLoop.pump(5);
    const boy = game.game.player[0];
    TestPage.pointer(canvas, 'pointerdown', boy.x, boy.y - 20);
    FrameLoop.pump(1); // ввод применяется в начале следующего тика
    expect(boy.state).toBe('charging');
    FrameLoop.pump(40);
    expect(boy.power).toBeGreaterThan(3);
    TestPage.pointer(canvas, 'pointermove', boy.x, boy.y - 60);
    TestPage.pointer(canvas, 'pointerup', boy.x, boy.y - 60);
    FrameLoop.pump(1);
    expect(game.game.balls.some((b) => b.owner === 'p')).toBe(true);
    FrameLoop.pump(600);
    expect(['playing', 'ending', 'over', 'banner']).toContain(game.state);
    game.destroy();
  });

  it('вне новогоднего сезона приветствия на экранах нет', async () => {
    document.body.innerHTML = '<div id="g"></div>';
    const { mount } = await TestPage.load();
    const host = document.getElementById('g');
    const game = mount(host, { seed: 3, date: '2026-11-07' });
    expect(host.shadowRoot.querySelector('.greet')).toBeNull();
    host.shadowRoot.querySelector('.btn').click();
    game.game.player.forEach((p) => { p.state = 'dead'; });
    FrameLoop.pump(200);
    expect(host.shadowRoot.querySelector('h1').textContent).toBe('Реванш уже ждёт!');
    expect(host.shadowRoot.querySelector('.greet')).toBeNull();
    game.destroy();
  });

  it('пауза по кнопке и продолжение', async () => {
    document.body.innerHTML = '<div id="g"></div>';
    const { mount } = await TestPage.load();
    const host = document.getElementById('g');
    const game = mount(host, { seed: 1 });
    host.shadowRoot.querySelector('.btn').click();
    FrameLoop.pump(3);
    host.shadowRoot.querySelector('.ib').click();
    expect(game.state).toBe('paused');
    expect(host.shadowRoot.querySelector('h1').textContent).toBe('Пауза');
    const tickBefore = game.game.tick;
    FrameLoop.pump(30);
    expect(game.game.tick).toBe(tickBefore);
    host.shadowRoot.querySelector('.btn').click();
    expect(game.state).toBe('playing');
    FrameLoop.pump(30);
    expect(game.game.tick).toBeGreaterThan(tickBefore);
  });

  it('повторный mount возвращает тот же экземпляр, destroy очищает интерфейс', async () => {
    document.body.innerHTML = '<div id="g"></div>';
    const { mount } = await TestPage.load();
    const host = document.getElementById('g');
    const a = mount(host);
    expect(mount(host)).toBe(a);
    a.destroy();
    expect(host.shadowRoot.childNodes.length).toBe(0);
    const b = mount(host);
    expect(b).not.toBe(a);
    b.destroy();
  });

  it('полный проигрыш показывает экран «Поражение» и кнопку «Играть снова»', async () => {
    document.body.innerHTML = '<div id="g"></div>';
    const { mount } = await TestPage.load();
    const host = document.getElementById('g');
    const game = mount(host, { seed: 3, date: '2027-01-03' });
    host.shadowRoot.querySelector('.btn').click();
    game.game.player.forEach((p) => { p.state = 'dead'; });
    FrameLoop.pump(200);
    expect(game.state).toBe('over');
    expect(host.shadowRoot.querySelector('h1').textContent).toBe('Реванш уже ждёт!');
    expect(host.shadowRoot.textContent).toContain('удача обязательно улыбнется. С Новым годом!');
    host.shadowRoot.querySelector('.btn').click();
    expect(game.state).toBe('playing');
    expect(game.game.round).toBe(1);
    game.destroy();
  });
});
