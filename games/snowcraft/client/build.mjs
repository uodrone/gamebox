// Сборка: один файл для подключения по CDN-ссылке (формат IIFE) + SRI-хеш + самодостаточная демо-страница.
import { build } from 'esbuild';
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';

class SnowCraftBuild {
  static async run() {
    const pkg = JSON.parse(readFileSync('package.json', 'utf8'));
    mkdirSync('dist', { recursive: true });

    const common = {
      entryPoints: ['src/index.js'],
      bundle: true,
      format: 'iife',
      globalName: 'SnowCraft',
      target: ['es2020'],
      legalComments: 'none',
      banner: { js: `/*! SnowCraft solo v${pkg.version} */` },
    };
    await build({ ...common, outfile: 'dist/snowcraft.js' });
    await build({ ...common, minify: true, outfile: 'dist/snowcraft.min.js' });

    // Сборка для платформы GameBox: соло + сетевая дуэль (глобальное имя SnowCraftPlatform).
    // CDN-сборка выше остаётся без сетевого кода, как требует соло-ТЗ.
    const platform = {
      ...common,
      entryPoints: ['src/net/platform-entry.js'],
      globalName: 'SnowCraftPlatform',
      footer: { js: 'SnowCraftPlatform = SnowCraftPlatform.SnowCraftPlatform;' },
      banner: { js: `/*! SnowCraft platform v${pkg.version} */` },
    };
    await build({ ...platform, outfile: 'dist/snowcraft-platform.js', sourcemap: true });
    await build({ ...platform, minify: true, outfile: 'dist/snowcraft-platform.min.js' });

    const min = readFileSync('dist/snowcraft.min.js');
    const sri = `sha384-${createHash('sha384').update(min).digest('base64')}`;
    writeFileSync('dist/snowcraft.min.js.sri.txt', `${sri}\n`);

    const inline = min.toString('utf8').replace(/<\/script/gi, '<\\/script');
    const demo = `<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>SnowCraft — демо</title>
<style>
  :root { color-scheme: light dark; --bg: #eef5fb; --ink: #12263f; --muted: #4a6482; }
  @media (prefers-color-scheme: dark) { :root { --bg: #0e1b2b; --ink: #e7f1fb; --muted: #9db6d0; } }
  body { margin: 0; min-height: 100vh; display: grid; place-items: center; background: var(--bg); color: var(--ink);
    font-family: ui-rounded, "SF Pro Rounded", "Segoe UI", system-ui, sans-serif; }
  main { width: min(960px, 100%); padding: 24px 16px 40px; }
  h1 { margin: 0 0 4px; font-size: clamp(24px, 4vw, 34px); letter-spacing: -0.02em; }
  p { margin: 0 0 16px; color: var(--muted); }
  code { font-size: 0.92em; }
</style>
</head>
<body>
<main>
  <h1>SnowCraft</h1>
  <p>Демо подключения: на странице есть только <code>&lt;div data-snowcraft&gt;</code> и один скрипт.</p>
  <div data-snowcraft></div>
  <p>Проверка новогодних текстов: добавьте к адресу страницы <code>?date=2026-12-20</code> (декабрь), <code>?date=2027-01-05</code> (начало января) или <code>?date=2026-11-07</code> (вне сезона).</p>
</main>
<script>
  // Необязательно: дата для проверки приветствий (в обычной работе берётся дата устройства).
  (function () {
    var d = new URLSearchParams(location.search).get('date');
    var el = document.querySelector('[data-snowcraft]');
    if (d && el) el.setAttribute('data-date', d);
  })();
</script>
<script>${inline}</script>
</body>
</html>
`;
    writeFileSync('dist/demo.html', demo);

    console.log(`snowcraft.js      ${(readFileSync('dist/snowcraft.js').length / 1024).toFixed(1)} КБ`);
    console.log(`snowcraft.min.js  ${(min.length / 1024).toFixed(1)} КБ`);
    console.log(`SRI: ${sri}`);
  }
}

await SnowCraftBuild.run();
