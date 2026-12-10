// Протокол GameBox (версия 2): бинарные кадры MessagePack, сообщение — массив [тип, данные] (docs/PROTOCOL.md).
// Здесь — справочники кодов SnowCraft и разбор строк снапшота; сам снапшот разбирает SnapshotDecoder.

export class NetProtocol {
  static VERSION = 2;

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
    owner_left: 'Создатель комнаты вышел, комната закрыта.',
    too_many_rooms: 'Слишком много открытых комнат.',
    unauthorized: 'Нужно войти заново.',
    expired: 'Время ожидания комнаты истекло.',
    room_crashed: 'На сервере произошла ошибка, матч прерван.',
    server_stopping: 'Сервер перезапускается.',
    protocol_outdated: 'Игра обновилась. Обновите страницу.',
    network: 'Нет соединения с сервером.',
  };

  static errorText(code) {
    return NetProtocol.ERRORS[code] || `Ошибка: ${code}`;
  }

  static boyFromRow(row, id) {
    return { id, x: row[0], y: row[1], state: NetProtocol.STATE_NAMES[row[2]] || 'ready', hits: row[3], power: row[4] };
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
