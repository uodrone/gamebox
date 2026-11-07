// Сквозная проверка Identity на запущенных сервисах: регистрация → письмо → подтверждение → вход →
// код авторизации с PKCE → токены → запрос к GameBox; затем сброс пароля и отзыв прежних сессий.
// Письма читаются из папки Identity (режим Email:Mode=Pickup, разработка).
// Запуск: node tools/smoke/identity-smoke.mjs [http://localhost:5090] [http://localhost:5080]
import { createHash, randomBytes } from 'node:crypto';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

class CookieJar {
  constructor() {
    this.cookies = new Map();
  }

  store(res) {
    for (const c of res.headers.getSetCookie?.() ?? []) {
      const [pair] = c.split(';');
      const eq = pair.indexOf('=');
      this.cookies.set(pair.slice(0, eq).trim(), pair.slice(eq + 1));
    }
  }

  header() {
    return [...this.cookies].map(([k, v]) => `${k}=${v}`).join('; ');
  }
}

class Browser {
  constructor(base) {
    this.base = base;
    this.jar = new CookieJar();
  }

  async get(url) {
    const res = await fetch(new URL(url, this.base), { redirect: 'manual', headers: { cookie: this.jar.header() } });
    this.jar.store(res);
    return res;
  }

  /** Отправка формы страницы Razor: берём антифорджери-токен со страницы. */
  async submit(pageUrl, fields) {
    const page = await this.get(pageUrl);
    const html = await page.text();
    const token = /name="__RequestVerificationToken" type="hidden" value="([^"]+)"/.exec(html)?.[1];
    if (!token) throw new Error(`Нет антифорджери-токена на ${pageUrl}`);
    const res = await fetch(new URL(pageUrl, this.base), {
      method: 'POST',
      redirect: 'manual',
      headers: { cookie: this.jar.header(), 'content-type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({ ...fields, __RequestVerificationToken: token }),
    });
    this.jar.store(res);
    return res;
  }
}

class MailBox {
  constructor(dir) {
    this.dir = dir;
  }

  /** Ссылка из самого свежего письма с заданной темой (quoted-printable раскодируется). */
  latestLink(subjectPart, since) {
    const files = readdirSync(this.dir).filter((f) => f.endsWith('.eml'))
      .map((f) => join(this.dir, f)).filter((f) => statSync(f).mtimeMs >= since)
      .sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs);
    for (const f of files) {
      const raw = readFileSync(f, 'utf8');
      const text = MailBox.decodeQp(raw);
      if (!MailBox.subject(raw).includes(subjectPart)) continue;
      const link = /href="([^"]+)"/.exec(text)?.[1];
      if (link) return link.replaceAll('&amp;', '&');
    }
    throw new Error(`Нет письма «${subjectPart}» в ${this.dir}`);
  }

  /** Есть ли письмо с такой темой, пришедшее после момента since. */
  has(subjectPart, since) {
    return readdirSync(this.dir).filter((f) => f.endsWith('.eml'))
      .map((f) => join(this.dir, f)).filter((f) => statSync(f).mtimeMs >= since)
      .some((f) => MailBox.subject(readFileSync(f, 'utf8')).includes(subjectPart));
  }

  static decodeQp(s) {
    if (!/Content-Transfer-Encoding: quoted-printable/i.test(s)) return s;
    return s.replace(/=\r?\n/g, '').replace(/=([0-9A-F]{2})/g, (_, h) => String.fromCharCode(parseInt(h, 16)));
  }

  static subject(raw) {
    const line = /^Subject: (.+)$/m.exec(raw)?.[1] ?? '';
    return line.replace(/=\?utf-8\?b\?([^?]+)\?=/gi, (_, b) => Buffer.from(b, 'base64').toString('utf8')).replace(/\s+/g, ' ');
  }
}

class IdentitySmoke {
  static async run(identity, gamebox) {
    const mail = new MailBox(fileURLToPath(new URL('../../server/src/GameBox.Identity/mail', import.meta.url)));
    const started = Date.now() - 1000;
    const email = `smoke-${Date.now()}@example.test`;
    const password = 'Snow!Ball2026';
    const b = new Browser(identity);

    const reg = await b.submit('/Account/Register', {
      'Input.Email': email, 'Input.Nick': 'Дымовой', 'Input.Password': password, 'Input.ConfirmPassword': password, 'Input.Consent': 'true',
    });
    IdentitySmoke.check(reg.status === 302 && reg.headers.get('location').includes('Notice'), 'регистрация → «проверьте почту»');

    const weak = await new Browser(identity).submit('/Account/Register', {
      'Input.Email': `weak-${Date.now()}@example.test`, 'Input.Nick': 'Слабый', 'Input.Password': 'password', 'Input.ConfirmPassword': 'password', 'Input.Consent': 'true',
    });
    IdentitySmoke.check(weak.status === 200 && (await weak.text()).includes('заглавная'), 'слабый пароль отклонён политикой');

    const login0 = await b.submit('/Account/Login', { 'Input.Email': email, 'Input.Password': password });
    IdentitySmoke.check(login0.status === 200 && (await login0.text()).includes('подтвердите адрес'), 'без подтверждения почты вход не пускает');

    const confirm = await b.get(mail.latestLink('Подтвердите адрес', started));
    IdentitySmoke.check((await confirm.text()).includes('Почта подтверждена'), 'ссылка из письма подтверждает адрес');

    const tokens = await IdentitySmoke.authorize(b, identity, email, password);
    const claims = JSON.parse(Buffer.from(tokens.access_token.split('.')[1], 'base64url'));
    IdentitySmoke.check(claims.player_type === 'account' && claims.name === 'Дымовой' && claims.aud === 'gamebox', 'код + PKCE → токен аккаунта');

    const me = await fetch(`${gamebox}/api/v1/leaderboards/snowcraft/solo`, { headers: { authorization: `Bearer ${tokens.access_token}` } });
    IdentitySmoke.check(me.ok, 'GameBox принимает токен аккаунта Identity');

    // сброс пароля: старые refresh-токены должны перестать работать
    const forgot = await new Browser(identity).submit('/Account/ForgotPassword', { 'Input.Email': email });
    IdentitySmoke.check(forgot.status === 302, 'запрос сброса пароля');
    const unknown = await new Browser(identity).submit('/Account/ForgotPassword', { 'Input.Email': `nobody-${Date.now()}@example.test` });
    IdentitySmoke.check(unknown.status === 302 && unknown.headers.get('location') === forgot.headers.get('location'), 'ответ одинаковый для несуществующего адреса');
    const resetUrl = new URL(mail.latestLink('Сброс пароля', started));
    const newPassword = 'Ice!Fort2027';
    const reset = await new Browser(identity).submit(`${resetUrl.pathname}${resetUrl.search}`, {
      'Input.Email': email, 'Input.Code': resetUrl.searchParams.get('code'), 'Input.Password': newPassword, 'Input.ConfirmPassword': newPassword,
    });
    IdentitySmoke.check(reset.status === 302 && reset.headers.get('location').includes('password-changed'), 'новый пароль сохранён');
    const refresh = await IdentitySmoke.token(identity, { grant_type: 'refresh_token', client_id: 'gamebox-web', refresh_token: tokens.refresh_token });
    IdentitySmoke.check(!refresh.ok, 'после сброса пароля прежний refresh-токен отозван');
    const oldPass = await new Browser(identity).submit('/Account/Login', { 'Input.Email': email, 'Input.Password': password });
    IdentitySmoke.check(oldPass.status === 200, 'старый пароль больше не подходит');
    const acc = new Browser(identity);
    const accTokens = await IdentitySmoke.authorize(acc, identity, email, newPassword);
    IdentitySmoke.check(true, 'вход с новым паролем');

    await IdentitySmoke.accountPage(acc, identity, mail, email, newPassword, accTokens);
    await IdentitySmoke.logout(acc, identity);
    await IdentitySmoke.deletion(new Browser(identity), identity, gamebox, email, 'Frost!Bite2028');
    console.log('OK');
  }

  /**
   * Удаление аккаунта: рекорд аккаунта есть в таблице GameBox → удаление на странице Identity →
   * фоновая доставка (outbox) стирает данные в GameBox. Identity должен знать адрес GameBox (Identity:GameBoxInternalUrl).
   */
  static async deletion(b, identity, gamebox, email, password) {
    const tokens = await IdentitySmoke.authorize(b, identity, email, password);
    const vectors = JSON.parse(readFileSync(new URL('../../shared/test-vectors/snowcraft/vectors.json', import.meta.url), 'utf8'));
    const run = vectors.vectors.find((v) => v.name === 'solo-finished-lost');
    const submit = await fetch(`${gamebox}/api/v1/solo-results`, {
      method: 'POST',
      headers: { 'content-type': 'application/json', authorization: `Bearer ${tokens.access_token}` },
      body: JSON.stringify({ game: 'snowcraft', seed: run.seed, endTick: run.endTick, log: run.log, score: run.final.score, version: 2 }),
    });
    IdentitySmoke.check((await submit.json()).stored === true, 'рекорд аккаунта записан в таблицу GameBox');
    const nick = JSON.parse(Buffer.from(tokens.access_token.split('.')[1], 'base64url')).name;
    const onBoard = async () => (await (await fetch(`${gamebox}/api/v1/leaderboards/snowcraft/solo?limit=100`)).json()).top.some((r) => r.nick === nick);
    IdentitySmoke.check(await onBoard(), `«${nick}» в таблице лидеров`);

    const deleted = await b.submit('/Account/Delete', { 'Input.Confirmation': password });
    IdentitySmoke.check(deleted.status === 302 && deleted.headers.get('location').includes('account-deleted'), 'аккаунт удалён на странице Identity');
    let gone = false;
    for (let i = 0; i < 40 && !gone; i++) {
      await new Promise((r) => setTimeout(r, 500));
      gone = !(await onBoard());
    }
    IdentitySmoke.check(gone, 'данные игрока стёрты в GameBox (доставка из outbox)');
    const late = await fetch(`${gamebox}/api/v1/solo-results`, {
      method: 'POST',
      headers: { 'content-type': 'application/json', authorization: `Bearer ${tokens.access_token}` },
      body: JSON.stringify({ game: 'snowcraft', seed: run.seed, endTick: run.endTick, log: run.log, score: run.final.score, version: 2 }),
    });
    IdentitySmoke.check((await late.json()).reason === 'account_deleted', 'ещё живой токен удалённого аккаунта не возвращает данные');
  }

  /** «Выйти» в игре: отзыв refresh-токена и завершение входа на Identity через endsession. */
  static async logout(b, identity) {
    const fresh = await (await IdentitySmoke.token(identity, { grant_type: 'urn:gamebox:grant-type:guest', client_id: 'gamebox-web', scope: 'gamebox offline_access' })).json();
    const revoke = await fetch(`${identity}/connect/revoke`, {
      method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({ client_id: 'gamebox-web', token: fresh.refresh_token, token_type_hint: 'refresh_token' }),
    });
    const reuse = await IdentitySmoke.token(identity, { grant_type: 'refresh_token', client_id: 'gamebox-web', refresh_token: fresh.refresh_token });
    IdentitySmoke.check(revoke.ok && !reuse.ok, 'отозванный refresh-токен не работает');

    const callback = 'http://localhost:5080/auth/callback.html';
    const end = await b.get(`/connect/endsession?${new URLSearchParams({ client_id: 'gamebox-web', post_logout_redirect_uri: callback, state: 'bye' })}`);
    const location = end.headers.get('location') ?? '';
    IdentitySmoke.check(end.status === 302 && location.startsWith(callback) && location.includes('state=bye'), 'выход возвращает на страницу игры со state');
    IdentitySmoke.check(!(await (await b.get('/')).text()).includes('Способы входа'), 'после выхода вход на Identity завершён');
  }

  /** Страница аккаунта: ник, смена пароля; браузер уже вошёл (cookie Identity). */
  static async accountPage(b, identity, mail, email, password, tokens) {
    const started = Date.now() - 1000;
    const home = await (await b.get('/')).text();
    IdentitySmoke.check(home.includes('Способы входа') && home.includes(email) && home.includes('Дымовой'), 'страница аккаунта: ник, почта, способы входа');

    const nick = await b.submit('/Account/Manage/Nick', { 'Input.Nick': 'Сугроб' });
    IdentitySmoke.check(nick.status === 302, 'ник сохранён');
    const afterNick = await (await b.get('/')).text();
    IdentitySmoke.check(afterNick.includes('Сугроб') && afterNick.includes('Ник изменён'), 'новый ник и уведомление на странице аккаунта');
    const refreshed = await (await IdentitySmoke.token(identity, { grant_type: 'refresh_token', client_id: 'gamebox-web', refresh_token: tokens.refresh_token })).json();
    const claims = JSON.parse(Buffer.from(refreshed.access_token.split('.')[1], 'base64url'));
    IdentitySmoke.check(claims.name === 'Сугроб', 'после обновления токена в игре новый ник');

    const wrong = await b.submit('/Account/Manage/Password', { 'Input.CurrentPassword': 'Wrong!Pass1', 'Input.Password': 'Frost!Bite2028', 'Input.ConfirmPassword': 'Frost!Bite2028' });
    IdentitySmoke.check(wrong.status === 200, 'смена пароля с неверным текущим отклонена');
    const changed = await b.submit('/Account/Manage/Password', { 'Input.CurrentPassword': password, 'Input.Password': 'Frost!Bite2028', 'Input.ConfirmPassword': 'Frost!Bite2028' });
    IdentitySmoke.check(changed.status === 302, 'пароль сменён');
    IdentitySmoke.check(mail.has('Пароль изменён', started), 'письмо о смене пароля');
    const revoked = await IdentitySmoke.token(identity, { grant_type: 'refresh_token', client_id: 'gamebox-web', refresh_token: refreshed.refresh_token });
    IdentitySmoke.check(!revoked.ok, 'после смены пароля прежний refresh-токен отозван');
    IdentitySmoke.check((await (await b.get('/')).text()).includes('Способы входа'), 'текущий вход на странице аккаунта сохранился');
  }

  static async authorize(b, identity, email, password) {
    const verifier = randomBytes(32).toString('base64url');
    const challenge = createHash('sha256').update(verifier).digest('base64url');
    const redirect = 'http://localhost:5080/auth/callback.html';
    const authorize = `/connect/authorize?${new URLSearchParams({
      client_id: 'gamebox-web', response_type: 'code', redirect_uri: redirect, scope: 'openid profile offline_access gamebox',
      state: 'smoke', code_challenge: challenge, code_challenge_method: 'S256',
    })}`;
    let res = await b.get(authorize);
    if (res.status === 302 && res.headers.get('location').includes('/Account/Login')) {
      const loginUrl = new URL(res.headers.get('location'), identity);
      res = await b.submit(`${loginUrl.pathname}${loginUrl.search}`, { 'Input.Email': email, 'Input.Password': password, ReturnUrl: loginUrl.searchParams.get('ReturnUrl') });
      if (res.status !== 302) throw new Error(`Вход не выполнен: ${res.status}`);
      res = await b.get(res.headers.get('location'));
    }
    const callback = new URL(res.headers.get('location'));
    if (callback.origin + callback.pathname !== redirect || callback.searchParams.get('state') !== 'smoke') throw new Error(`Неожиданный возврат: ${callback}`);
    const tokenRes = await IdentitySmoke.token(identity, {
      grant_type: 'authorization_code', client_id: 'gamebox-web', code: callback.searchParams.get('code'), redirect_uri: redirect, code_verifier: verifier,
    });
    return tokenRes.json();
  }

  static token(identity, fields) {
    return fetch(`${identity}/connect/token`, {
      method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams(fields),
    });
  }

  static check(cond, what) {
    if (!cond) throw new Error(`Проверка не прошла: ${what}`);
    console.log(`  ✓ ${what}`);
  }
}

IdentitySmoke.run(process.argv[2] || 'http://localhost:5090', process.argv[3] || 'http://localhost:5080').catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
