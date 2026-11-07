// Тексты сетевой дуэли.
import { DUEL_WINS_TO_MATCH } from '../config.js';

export class DuelText {
  static connecting = 'Подключаемся…';
  static lobbyTitle = 'Дуэль 3 на 3';
  static seriesLabel = 'Серия';
  static waitingOpponent = 'Ждём соперника. Отправьте ему ссылку-приглашение.';
  static rules = `Серия до ${DUEL_WINS_TO_MATCH} побед. У каждого по три мальчика, мальчик выбывает со второго попадания.`;
  static youAreRed = 'Вы играете красными (справа внизу).';
  static youAreGreen = 'Вы играете зелёными (слева вверху).';
  static ready = 'Я готов!';
  static notReady = 'Подождите, я не готов';
  static waitReady = 'Ждём, пока соперник нажмёт «Готов»…';
  static countdown = 'Матч начинается!';
  static countdownSub = 'Приготовьтесь…';
  static roundYours = (n) => `Раунд ${n} за вами!`;
  static roundTheirs = (n) => `Раунд ${n} за соперником`;
  static roundDraw = (n) => `Раунд ${n}: ничья`;
  static nextRound = (w) => `Счёт серии ${w}`;
  static won = 'Победа в дуэли!';
  static lost = 'Соперник оказался сильнее';
  static draw = 'Ничья';
  static forfeit = 'Соперник покинул матч.';
  static series = (my, their) => `Счёт серии: ${my} : ${their}`;
  static toMenu = 'В меню';
  static lostLink = 'Связь потеряна';
  static reconnecting = 'Переподключаемся…';
  static failed = 'Матч недоступен';
  static player = (p, me) => `${p.nick || 'Свободное место'}${me ? ' (вы)' : ''} — ${!p.nick ? 'ждём' : !p.connected ? 'нет связи' : p.ready ? 'готов' : 'не готов'}`;
}
