// Сверка переменных окружения: compose-файлы ↔ env-template.txt своей папки ↔ docs/ENVIRONMENT.md.
// Запуск из корня репозитория: node tools/ci/check-env.mjs
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

class EnvCheck {
  static DEPLOY = ['deploy/standalone', 'deploy/home', 'deploy/internal', 'deploy/vps', 'deploy/dev'];
  static SERVICES = ['server/src/GameBox.Server', 'server/src/GameBox.Identity'];
  static DOC = 'docs/ENVIRONMENT.md';

  constructor() {
    this.errors = [];
  }

  /** Имена из шаблона: строки ИМЯ=значение (комментарии пропускаются). */
  static templateVars(path) {
    return readFileSync(path, 'utf8').split(/\r?\n/)
      .map((line) => /^([A-Za-z_][A-Za-z0-9_]*)=/.exec(line)?.[1])
      .filter(Boolean);
  }

  /** Переменные, которые compose подставляет из .env: ${ИМЯ…}, но не $${…} (переменная самого контейнера). */
  static composeVars(path) {
    const text = readFileSync(path, 'utf8');
    return [...new Set([...text.matchAll(/(?<!\$)\$\{([A-Z_][A-Z0-9_]*)/g)].map((m) => m[1]))];
  }

  /** Имена из документа: `ИМЯ` в обратных кавычках; N — номер элемента массива, <…> — любой сегмент. */
  static docPatterns(path) {
    const names = [...readFileSync(path, 'utf8').matchAll(/`([A-Za-z_][A-Za-z0-9_<>а-яё]*)`/g)].map((m) => m[1]);
    return names.map((n) => new RegExp(`^${n.replace(/<[^>]+>/g, '[^_]+').replace(/__N(?=__|$)/g, '__\\d+')}$`));
  }

  run() {
    const documented = EnvCheck.docPatterns(EnvCheck.DOC);
    const isDocumented = (name) => documented.some((re) => re.test(name));

    for (const dir of EnvCheck.DEPLOY) {
      const template = join(dir, 'env-template.txt');
      if (!existsSync(template)) {
        this.errors.push(`${dir}: нет env-template.txt`);
        continue;
      }
      const fromTemplate = new Set(EnvCheck.templateVars(template));
      const fromCompose = EnvCheck.composeVars(join(dir, 'compose.yml'));
      for (const name of fromCompose) {
        if (!fromTemplate.has(name)) this.errors.push(`${dir}/compose.yml использует ${name}, но его нет в env-template.txt`);
      }
      for (const name of fromTemplate) {
        if (!fromCompose.includes(name)) this.errors.push(`${template}: ${name} не используется в compose.yml`);
      }
    }

    for (const dir of [...EnvCheck.DEPLOY, ...EnvCheck.SERVICES]) {
      const template = join(dir, 'env-template.txt');
      if (!existsSync(template)) {
        this.errors.push(`${dir}: нет env-template.txt`);
        continue;
      }
      for (const name of EnvCheck.templateVars(template)) {
        if (!isDocumented(name)) this.errors.push(`${template}: ${name} не описан в ${EnvCheck.DOC}`);
      }
    }

    if (this.errors.length) {
      for (const e of this.errors) console.error(`✗ ${e}`);
      process.exitCode = 1;
    } else {
      console.log('✓ переменные окружения: compose, шаблоны и docs/ENVIRONMENT.md согласованы');
    }
  }
}

new EnvCheck().run();
