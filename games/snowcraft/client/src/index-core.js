// Подключение игры к контейнеру без побочных эффектов (используется и CDN-сборкой, и сборкой платформы).
import { SnowCraftGame } from './game.js';

export const version = '1.1.0';

export class SnowCraftLoader {
  static registry = new WeakMap();

  /** Создать игру в контейнере (повторный вызов для того же контейнера вернёт ту же игру). */
  static mount(target, options = {}) {
    const el = typeof target === 'string' ? document.querySelector(target) : target;
    if (!el) throw new Error('SnowCraft: контейнер не найден');
    const existing = SnowCraftLoader.registry.get(el);
    if (existing) return existing;
    const inst = new SnowCraftGame(el, options);
    const destroy = inst.destroy.bind(inst);
    inst.destroy = () => {
      destroy();
      SnowCraftLoader.registry.delete(el);
    };
    SnowCraftLoader.registry.set(el, inst);
    return inst;
  }

  static readOptions(el) {
    const d = el.dataset;
    return {
      sound: d.sound !== 'off',
      seed: d.seed ? Number(d.seed) >>> 0 : null,
      date: d.date || null,
    };
  }

  /** Подключить игру ко всем элементам [data-snowcraft]. */
  static mountAll(root = document) {
    root.querySelectorAll('[data-snowcraft]').forEach((el) => {
      if (!SnowCraftLoader.registry.has(el)) SnowCraftLoader.mount(el, SnowCraftLoader.readOptions(el));
    });
  }

  /** Автоподключение после загрузки страницы. */
  static autoStart() {
    if (typeof document === 'undefined') return;
    if (document.readyState === 'loading') {
      document.addEventListener('DOMContentLoaded', () => SnowCraftLoader.mountAll());
    } else {
      SnowCraftLoader.mountAll();
    }
  }
}

// Публичный API CDN-версии остаётся прежним: SnowCraft.mount(el, opts), SnowCraft.mountAll().
export const mount = SnowCraftLoader.mount;
export const mountAll = SnowCraftLoader.mountAll;
