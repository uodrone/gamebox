// Ник игрока запоминается в браузере, чтобы не вводить его после каждой партии. Только удобство:
// в iframe хранилище может быть недоступно — тогда ник живёт до закрытия страницы.
export class NickMemory {
  private static readonly KEY = 'snowcraft.nick.v1';
  private value = '';

  constructor() {
    try {
      this.value = window.localStorage.getItem(NickMemory.KEY) ?? '';
    } catch {
      // хранилище недоступно
    }
  }

  get nick(): string {
    return this.value;
  }

  set nick(value: string) {
    this.value = value.trim();
    try {
      window.localStorage.setItem(NickMemory.KEY, this.value);
    } catch {
      // хранилище недоступно
    }
  }
}
