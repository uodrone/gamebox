// Отдельная версия SnowCraft без Docker (docs/STANDALONE-NATIVE.md): собирает готовую папку сайта —
// сервер игр (.NET 10, framework-dependent), страница игры в wwwroot, web.config для IIS и страница проверки встраивания.
// Запуск из корня репозитория:
//   node deploy/native/build-package.mjs [--out папка] [--site http://localhost:8090/] [--embed http://localhost:8091] [--admin-token токен]
// Повторная сборка в ту же папку сохраняет её web.config (настройки администратора) и останавливает сайт IIS на время копирования.
import { spawnSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readdirSync, readFileSync, rmdirSync, unlinkSync, writeFileSync } from 'node:fs';
import { randomBytes } from 'node:crypto';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

class NativePackage {
  static ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
  static HERE = join(NativePackage.ROOT, 'deploy/native');

  constructor(argv) {
    const option = (name, fallback) => {
      const index = argv.indexOf(`--${name}`);
      return index >= 0 && argv[index + 1] ? argv[index + 1] : fallback;
    };
    this.out = resolve(option('out', join(NativePackage.HERE, 'out/snowcraft')));
    this.siteUrl = new URL(option('site', 'http://localhost:8090/'));
    this.embedOrigin = new URL(option('embed', 'http://localhost:8091')).origin;
    this.adminToken = option('admin-token', '');
  }

  run() {
    const keptConfig = this.readExistingConfig();
    const offline = join(this.out, 'app_offline.htm');
    mkdirSync(this.out, { recursive: true });
    // IIS (модуль ASP.NET Core) останавливает приложение, пока в папке лежит app_offline.htm, и отпускает файлы
    writeFileSync(offline, '<!doctype html><meta charset="utf-8"><p>SnowCraft обновляется, обновите страницу через минуту.</p>');
    try {
      this.buildClient();
      this.publishServer();
      this.copyPage();
      writeFileSync(join(this.out, 'web.config'), keptConfig ?? this.renderConfig());
      this.writeEmbedTest();
    } finally {
      if (existsSync(offline)) unlinkSync(offline);
    }
    console.log(`\n✓ Папка сайта: ${this.out}`);
    console.log(keptConfig
      ? '  web.config сохранён из прошлой сборки (настройки не менялись)'
      : `  web.config создан: адрес игры ${this.siteUrl.href}, сайт для встраивания ${this.embedOrigin}, секрет сгенерирован`);
    console.log(`  Страница проверки встраивания: ${join(this.out, '..', 'embed-test')}`);
  }

  readExistingConfig() {
    const path = join(this.out, 'web.config');
    if (!existsSync(path)) return null;
    const text = readFileSync(path, 'utf8');
    return text.includes('GameBox__TokenSecret') ? text : null; // web.config от dotnet publish без настроек не считается
  }

  buildClient() {
    for (const dir of ['games/snowcraft/client', 'frontend']) {
      const cwd = join(NativePackage.ROOT, dir);
      if (!existsSync(join(cwd, 'node_modules'))) NativePackage.exec('npm', ['install', '--no-audit', '--no-fund'], cwd);
    }
    NativePackage.exec('npm', ['run', 'build'], join(NativePackage.ROOT, 'games/snowcraft/client'));
    NativePackage.exec('npm', ['run', 'build:standalone'], join(NativePackage.ROOT, 'frontend'));
  }

  publishServer() {
    NativePackage.exec('dotnet', ['publish', 'server/src/GameBox.Server/GameBox.Server.csproj',
      '-c', 'Release', '-o', this.out, '--no-self-contained'],NativePackage.ROOT);
  }

  copyPage() {
    const page = join(this.out, 'wwwroot');
    NativePackage.removeDirectory(page);
    NativePackage.copyDirectory(join(NativePackage.ROOT, 'frontend/dist-standalone'), page);
  }

  /** Удаление папки без fs.rmSync: в Node.js 24.9 на Windows он молча не удаляет файлы. */
  static removeDirectory(path) {
    if (!existsSync(path)) return;
    for (const entry of readdirSync(path, { withFileTypes: true })) {
      const child = join(path, entry.name);
      if (entry.isDirectory()) NativePackage.removeDirectory(child);
      else unlinkSync(child);
    }
    rmdirSync(path);
  }

  /** Копия папки без fs.cpSync: в Node.js 24.9 на Windows он аварийно завершает процесс. */
  static copyDirectory(from, to) {
    mkdirSync(to, { recursive: true });
    for (const entry of readdirSync(from, { withFileTypes: true })) {
      const source = join(from, entry.name);
      const target = join(to, entry.name);
      if (entry.isDirectory()) NativePackage.copyDirectory(source, target);
      else copyFileSync(source, target);
    }
  }

  renderConfig() {
    const values = {
      SITE_URL: this.siteUrl.href,
      SITE_ORIGIN: this.siteUrl.origin,
      EMBED_ORIGIN: this.embedOrigin,
      TOKEN_SECRET: randomBytes(36).toString('base64url'),
      ADMIN_TOKEN: this.adminToken,
    };
    return readFileSync(join(NativePackage.HERE, 'web.config'), 'utf8')
      .replace(/__([A-Z_]+)__/g, (match, name) => (name in values ? NativePackage.xml(values[name]) : match));
  }

  writeEmbedTest() {
    const dir = join(this.out, '..', 'embed-test');
    mkdirSync(dir, { recursive: true });
    const html = readFileSync(join(NativePackage.HERE, 'embed-test.html'), 'utf8')
      .replaceAll('__SITE_URL__', NativePackage.xml(this.siteUrl.href));
    writeFileSync(join(dir, 'index.html'), html);
  }

  static xml(value) {
    return value.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  }

  static exec(command, args, cwd) {
    console.log(`\n> ${command} ${args.join(' ')}   (${cwd})`);
    // npm на Windows — npm.cmd, его запускает только оболочка; аргументы с пробелами — в кавычках
    const result = process.platform === 'win32'
      ? spawnSync([command, ...args].map((a) => (/\s/.test(a) ? `"${a}"` : a)).join(' '), { cwd, stdio: 'inherit', shell: true })
      : spawnSync(command, args, { cwd, stdio: 'inherit' });
    if (result.status !== 0) throw new Error(`${command} ${args[0]}: код ${result.status}`);
  }
}

new NativePackage(process.argv.slice(2)).run();
