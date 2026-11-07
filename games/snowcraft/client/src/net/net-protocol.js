// Протокол GameBox (версия 1) и разбор снапшотов SnowCraft.
// Обёртка: { t: тип, v: версия, room: код, d: данные }. Снапшот дуэли — компактные массивы (см. SnowCraftDuelRoom.cs).

export class NetProtocol {
  static VERSION = 1;

  static STATE_NAMES = {
    1: 'ready', 2: 'charging', 3: 'throw', 4: 'dazed', 5: 'dead',
    6: 'walk', 7: 'windup', 8: 'cock', 9: 'toss', 10: 'ow', 11: 'down', 12: 'recover',
  };

  static PHASE_NAMES = ['idle', 'playing', 'roundWon', 'lost', 'won', 'matchOver'];
  static OBSTACLE_KINDS = ['fort', 'bigTree', 'tree'];
  static SIDES = ['p', 'e'];
  static CMD = { grab: 0, move: 1, release: 2, cancel: 3 };

  /** Понятные тексты для кодов ошибок сервера. */
  static ERRORS = {
    room_not_found: 'Комната не найдена или срок приглашения истёк.',
    room_full: 'В этой комнате уже два игрока.',
    room_closed: 'Комната уже закрыта.',
    bad_ticket: 'Приглашение недействительно.',
    rate_limited: 'Слишком много запросов. Подождите немного.',
    replaced: 'Игра открыта в другой вкладке.',
    too_many_rooms: 'Слишком много открытых комнат.',
    unauthorized: 'Нужно войти заново.',
    expired: 'Время ожидания комнаты истекло.',
    room_crashed: 'На сервере произошла ошибка, матч прерван.',
    server_stopping: 'Сервер перезапускается.',
    network: 'Нет соединения с сервером.',
  };

  static errorText(code) {
    return NetProtocol.ERRORS[code] || `Ошибка: ${code}`;
  }

  static boyFromRow(row, id) {
    return { id, x: row[0], y: row[1], state: NetProtocol.STATE_NAMES[row[2]] || 'ready', hits: row[3], power: row[4] };
  }

  /** Снапшот сервера → объект с полями, привычными рендеру (player, enemies, balls, obstacles). */
  static decodeSnapshot(d) {
    return {
      tick: d.tick,
      phase: NetProtocol.PHASE_NAMES[d.ph] || 'idle',
      round: d.r,
      roundTicks: d.rt,
      wins: { p: d.w[0], e: d.w[1] },
      winner: d.win >= 0 ? NetProtocol.SIDES[d.win] : null,
      player: d.p.map((row, i) => NetProtocol.boyFromRow(row, i)),
      enemies: d.e.map((row, i) => NetProtocol.boyFromRow(row, i)),
      balls: d.b.map((row) => ({ id: row[0], owner: NetProtocol.SIDES[row[1]], x: row[2], y: row[3] })),
      obstacles: d.o.map((row) => ({ kind: NetProtocol.OBSTACLE_KINDS[row[0]], x: row[1], y: row[2], rx: row[3], ry: row[4] })),
      events: (d.ev || []).map((row) => NetProtocol.decodeEvent(row, d.tick)),
    };
  }

  static decodeEvent(row, tick) {
    const [type, side, x, y, value] = row;
    const e = { type, side: side >= 0 ? NetProtocol.SIDES[side] : null, x, y, value, tick };
    if (type === 'blocked') e.kind = NetProtocol.OBSTACLE_KINDS[value];
    if (type === 'throw') { e.owner = e.side; e.power = value; }
    if (type === 'score') e.delta = value;
    return e;
  }
}
