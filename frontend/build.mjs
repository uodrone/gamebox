// Сборка Frontend: статика из public/, загрузчик встраивания (embed.js), скрипт страницы игры
// и клиентская сборка SnowCraft из games/snowcraft/client/dist. Результат — dist/ (раздаётся VPS/CDN или сервером в разработке).
// С ключом --standalone — отдельная версия SnowCraft без платформы в dist-standalone/.
import { build } from 'esbuild';
import { copyFileSync, existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { createHash } from 'node:crypto';

/** Рекурсивное копирование. fs.cpSync в Node 24 на Windows падает на путях с кириллицей. */
class Files {
  static copy(from, to) {
    mkdirSync(to, { recursive: true });
    for (const e of readdirSync(from, { withFileTypes: true })) {
      const a = join(from, e.name);
      const b = join(to, e.name);
      if (e.isDirectory()) Files.copy(a, b);
      else copyFileSync(a, b);
    }
  }
}
class FrontendBuild {
  static OUT = 'dist';
  static GAME_DIST = '../games/snowcraft/client/dist';

  static async run() {
    mkdirSync(FrontendBuild.OUT, { recursive: true });
    Files.copy('public', FrontendBuild.OUT);
    const common = { bundle: true, format: 'iife', target: ['es2020'], legalComments: 'none', minify: true, sourcemap: true };
    await build({ ...common, entryPoints: ['src/embed/loader.ts'], outfile: `${FrontendBuild.OUT}/embed.js` });
    await build({ ...common, entryPoints: ['src/shell/snowcraft-page.ts'], outfile: `${FrontendBuild.OUT}/assets/snowcraft-page.js` });
    await build({ ...common, entryPoints: ['src/auth/auth-callback.ts'], outfile: `${FrontendBuild.OUT}/assets/auth-callback.js` });
    await build({ ...common, entryPoints: ['src/shell/catalog-page.ts'], outfile: `${FrontendBuild.OUT}/assets/catalog-page.js` });
    FrontendBuild.copyGame();
    FrontendBuild.report();
  }

  static copyGame() {
    const src = `${FrontendBuild.GAME_DIST}/snowcraft-platform.min.js`;
    if (!existsSync(src)) {
      throw new Error('Нет сборки игры: выполните npm run build в games/snowcraft/client');
    }
    mkdirSync(`${FrontendBuild.OUT}/assets`, { recursive: true });
    copyFileSync(src, `${FrontendBuild.OUT}/assets/snowcraft-platform.min.js`);
  }

  static report() {
    for (const f of ['embed.js', 'assets/snowcraft-page.js', 'assets/snowcraft-platform.min.js']) {
      const buf = readFileSync(`${FrontendBuild.OUT}/${f}`);
      const sri = `sha384-${createHash('sha384').update(buf).digest('base64')}`;
      console.log(`${f.padEnd(36)} ${(buf.length / 1024).toFixed(1).padStart(6)} КБ  ${sri}`);
    }
    writeFileSync(`${FrontendBuild.OUT}/build.txt`, `${new Date().toISOString()}\n`);
  }
}

/**
 * Отдельная версия SnowCraft (без платформы и аккаунтов, docs/STANDALONE.md): страница игры в корне сайта
 * и по адресу games/snowcraft/, загрузчик встраивания и сборка игры. Раздаёт её сам сервер игр (GameBox:StaticRoot).
 */
class StandaloneBuild {
  static OUT = 'dist-standalone';

  static async run() {
    const out = StandaloneBuild.OUT;
    mkdirSync(`${out}/assets`, { recursive: true });
    mkdirSync(`${out}/games/snowcraft`, { recursive: true });
    const common = { bundle: true, format: 'iife', target: ['es2020'], legalComments: 'none', minify: true, sourcemap: true };
    await build({ ...common, entryPoints: ['src/embed/loader.ts'], outfile: `${out}/embed.js` });
    await build({ ...common, entryPoints: ['src/standalone/standalone-page.ts'], outfile: `${out}/assets/standalone-page.js` });
    copyFileSync('public/assets/platform.css', `${out}/assets/platform.css`);
    copyFileSync('standalone/standalone.css', `${out}/assets/standalone.css`);
    mkdirSync(`${out}/assets/standalone`, { recursive: true });
    for (const img of readdirSync('standalone/img')) copyFileSync(`standalone/img/${img}`, `${out}/assets/standalone/${img}`);
    const game = `${FrontendBuild.GAME_DIST}/snowcraft-platform.min.js`;
    if (!existsSync(game)) throw new Error('Нет сборки игры: выполните npm run build в games/snowcraft/client');
    copyFileSync(game, `${out}/assets/snowcraft-platform.min.js`);
    const page = StandaloneBuild.versioned(readFileSync('standalone/index.html', 'utf8'), out);
    writeFileSync(`${out}/index.html`, page);
    writeFileSync(`${out}/games/snowcraft/index.html`, page);
    writeFileSync(`${out}/build.txt`, `${new Date().toISOString()}
`);
    for (const f of ['embed.js', 'assets/standalone-page.js', 'assets/snowcraft-platform.min.js']) {
      console.log(`${f.padEnd(36)} ${(readFileSync(`${out}/${f}`).length / 1024).toFixed(1).padStart(6)} КБ`);
    }
  }

  /**
   * Ссылки страницы на /assets/… получают ?v=<хеш содержимого>: после выкладки браузер берёт новые стили и скрипты,
   * а не закэшированные прежние (сервер отдаёт статику без явных правил кэширования).
   */
  static versioned(html, out) {
    return html.replace(/(src|href)="\/assets\/([^"?]+)"/g, (whole, attr, file) => {
      const path = `${out}/assets/${file}`;
      if (!existsSync(path)) throw new Error(`index.html ссылается на отсутствующий ${path}`);
      const hash = createHash('sha256').update(readFileSync(path)).digest('hex').slice(0, 10);
      return `${attr}="/assets/${file}?v=${hash}"`;
    });
  }
}

if (process.argv.includes('--standalone')) await StandaloneBuild.run();
else await FrontendBuild.run();
