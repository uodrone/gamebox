// Таблица рекордов по нику: топ N, строка «вы» для ника, который только что сохранил результат.
import type { NickBoard, NickBoardRow, NickScoresClient } from './nick-scores-client';

export class NickBoardView {
  static readonly ICON = '/assets/standalone/mode-records.png';

  private loading = 0;
  private highlight: string | null = null;

  constructor(
    private readonly root: HTMLElement,
    private readonly client: NickScoresClient,
  ) {
    const icon = document.createElement('img');
    icon.className = 'lb-icon';
    icon.src = NickBoardView.ICON;
    icon.alt = '';
    const body = document.createElement('div');
    body.className = 'lb-body';
    const main = document.createElement('div');
    main.className = 'lb-main';
    main.append(NickBoardView.text('h2', 'lb-title', 'Рекорды'), body);
    this.root.replaceChildren(icon, main);
  }

  /** Подсветить ник (свой последний сохранённый результат). */
  mark(nick: string | null): void {
    this.highlight = nick ? NickBoardView.key(nick) : null;
  }

  async refresh(): Promise<void> {
    const ticket = ++this.loading;
    const body = this.part('.lb-body');
    body.setAttribute('aria-busy', 'true');
    try {
      const data = await this.client.board(10);
      if (ticket === this.loading) this.render(data);
    } catch {
      if (ticket === this.loading) body.replaceChildren(NickBoardView.text('p', 'lb-empty', 'Таблица сейчас недоступна.'));
    } finally {
      body.removeAttribute('aria-busy');
    }
  }

  private render(data: NickBoard): void {
    const body = this.part('.lb-body');
    if (!data.top.length) {
      body.replaceChildren(NickBoardView.text('p', 'lb-empty', 'Таблица сейчас пуста'));
      return;
    }
    const table = document.createElement('table');
    table.className = 'lb-table';
    const head = table.createTHead().insertRow();
    for (const h of ['#', 'Игрок', 'Раунд', 'Очки']) head.append(NickBoardView.text('th', '', h));
    const tbody = table.createTBody();
    for (const row of data.top) this.addRow(tbody, row);
    body.replaceChildren(table, NickBoardView.text('p', 'lb-hint', `Всего игроков в таблице: ${data.total}`));
  }

  private addRow(tbody: HTMLTableSectionElement, row: NickBoardRow): void {
    const tr = tbody.insertRow();
    const mine = this.highlight !== null && NickBoardView.key(row.nick) === this.highlight;
    if (mine) tr.className = 'is-me';
    tr.append(
      NickBoardView.text('td', 'lb-rank', String(row.rank)),
      NickBoardView.text('td', 'lb-nick', mine ? `${row.nick} (вы)` : row.nick),
      NickBoardView.text('td', 'lb-round', String(row.round)),
      NickBoardView.text('td', 'lb-value', String(row.value)),
    );
  }

  /** Как на сервере: без регистра, ё = е, без лишних пробелов. */
  static key(nick: string): string {
    return nick.trim().replace(/\s+/g, ' ').toLowerCase().replace(/ё/g, 'е');
  }

  private part(selector: string): HTMLElement {
    const el = this.root.querySelector<HTMLElement>(selector);
    if (!el) throw new Error(`Нет элемента ${selector}`);
    return el;
  }

  private static text(tag: string, className: string, text: string): HTMLElement {
    const el = document.createElement(tag);
    if (className) el.className = className;
    el.textContent = text;
    return el;
  }
}
