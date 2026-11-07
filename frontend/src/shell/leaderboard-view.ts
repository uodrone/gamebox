// Таблица лидеров на странице игры: вкладки режимов, топ N и строка «вы» (ТЗ FR-4).
import type { GameBoxApi, LeaderboardResponse, LeaderboardRow } from './snowcraft-platform';

export class LeaderboardView {
  static readonly MODES: ReadonlyArray<{ id: string; title: string; unit: string }> = [
    { id: 'solo', title: 'С компьютером', unit: 'очки' },
    { id: 'duel', title: 'Дуэли', unit: 'победы' },
  ];

  private mode = 'solo';
  private loading = 0;

  constructor(
    private readonly root: HTMLElement,
    private readonly api: GameBoxApi,
    private readonly game: string,
  ) {
    this.renderShell();
  }

  /** Перезагрузить текущую вкладку. */
  async refresh(): Promise<void> {
    const ticket = ++this.loading;
    const body = this.part('.lb-body');
    body.setAttribute('aria-busy', 'true');
    try {
      const data = await this.api.leaderboard(this.game, this.mode, 10);
      if (ticket === this.loading) this.renderTable(data);
    } catch {
      if (ticket === this.loading) body.replaceChildren(LeaderboardView.text('p', 'lb-empty', 'Таблица сейчас недоступна.'));
    } finally {
      body.removeAttribute('aria-busy');
    }
  }

  show(mode: string): void {
    this.mode = mode;
    for (const tab of this.root.querySelectorAll<HTMLButtonElement>('.lb-tab')) {
      tab.setAttribute('aria-selected', String(tab.dataset.mode === mode));
    }
    void this.refresh();
  }

  private renderShell(): void {
    const tabs = document.createElement('div');
    tabs.className = 'lb-tabs';
    tabs.setAttribute('role', 'tablist');
    for (const m of LeaderboardView.MODES) {
      const b = LeaderboardView.text('button', 'lb-tab', m.title) as HTMLButtonElement;
      b.type = 'button';
      b.dataset.mode = m.id;
      b.setAttribute('role', 'tab');
      b.setAttribute('aria-selected', String(m.id === this.mode));
      b.addEventListener('click', () => this.show(m.id));
      tabs.append(b);
    }
    const body = document.createElement('div');
    body.className = 'lb-body';
    this.root.replaceChildren(LeaderboardView.text('h2', 'lb-title', 'Таблица лидеров'), tabs, body);
  }

  private renderTable(data: LeaderboardResponse): void {
    const body = this.part('.lb-body');
    const unit = LeaderboardView.MODES.find((m) => m.id === data.mode)?.unit ?? '';
    if (!data.top.length) {
      body.replaceChildren(LeaderboardView.text('p', 'lb-empty', 'Здесь пока никого нет. Станьте первым!'));
      return;
    }
    const table = document.createElement('table');
    table.className = 'lb-table';
    const head = table.createTHead().insertRow();
    for (const h of ['#', 'Игрок', unit]) head.append(LeaderboardView.text('th', '', h));
    const tbody = table.createTBody();
    for (const row of data.top) LeaderboardView.addRow(tbody, row);
    const parts: HTMLElement[] = [table];
    if (data.me && !data.top.some((r) => r.isMe)) {
      parts.push(LeaderboardView.text('p', 'lb-me', `Вы: ${data.me.rank}-е место из ${data.total} (${data.me.value} ${unit})`));
    } else if (!data.me && this.api.isGuest) {
      parts.push(LeaderboardView.text('p', 'lb-hint', 'Результаты гостей в таблицу не попадают — войдите, чтобы участвовать.'));
    }
    body.replaceChildren(...parts);
  }

  private static addRow(tbody: HTMLTableSectionElement, row: LeaderboardRow): void {
    const tr = tbody.insertRow();
    if (row.isMe) tr.className = 'is-me';
    tr.append(
      LeaderboardView.text('td', 'lb-rank', String(row.rank)),
      LeaderboardView.text('td', 'lb-nick', row.isMe ? `${row.nick} (вы)` : row.nick),
      LeaderboardView.text('td', 'lb-value', String(row.value)),
    );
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
