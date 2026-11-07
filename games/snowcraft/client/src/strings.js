// Тексты интерфейса (русский язык).
import { FINAL_ROUND } from './config.js';

export const T = {
  title: 'SnowCraft',
  round: 'Раунд',
  score: 'Очки',
  foes: 'Соперники',
  how: [
    'Нажми на своего мальчика, потяни его по полю и держи кнопку: сила броска растёт.',
    'Отпусти кнопку — бросок. Твой мальчик выбывает со 2-го попадания, соперник — с 3-го.',
    `Выбей всех мальчиков компьютера и пройди ${FINAL_ROUND} раундов.`,
  ],
  play: 'Играть',
  again: 'Играть снова',
  paused: 'Пауза',
  resume: 'Продолжить',
  lost: 'Поражение',
  won: 'Победа!',
  roundWon: (n) => `Раунд ${n} выигран!`,
  roundNext: (m) => `Дальше: у компьютера ${m} ${m % 10 === 1 && m % 100 !== 11 ? 'мальчик' : (m % 10 >= 2 && m % 10 <= 4 && (m % 100 < 12 || m % 100 > 14)) ? 'мальчика' : 'мальчиков'}`,
  reached: (r) => `Дошёл до раунда ${r} из ${FINAL_ROUND}`,
  finalScore: (s) => `Очки: ${s}`,
  pauseBtn: 'Пауза',
  soundOn: 'Звук включён',
  soundOff: 'Звук выключен',
  canvasLabel: 'Игровое поле SnowCraft',
  greetingBefore: 'С наступающим Новым годом!',
  greetingAfter: 'С Новым годом!',
  revenge: 'Реванш уже ждёт!',
  wishLostNewYear: 'Пусть в новом году удача будет на вашей стороне.',
  wishLost: 'Удача любит упорных: следующая партия обязательно получится.',
  wishWonNewYear: 'Пусть и в новом году всё получается с первого броска!',
  cheer: 'Поздравляем, чемпион!',
  speech: `${FINAL_ROUND} раундов позади, и ни один бросок не прошёл зря. Ты выстоял против десятков соперников и доказал: терпение, меткость и холодная голова побеждают любое число противников. Забирай это настроение с собой: любой вызов проходится так же, раунд за раундом, бросок за броском.`,
};

/** Новогоднее приветствие по сезону либо пустая строка. */
export function seasonGreeting(mood) {
  if (mood === 'before') return T.greetingBefore;
  if (mood === 'after') return T.greetingAfter;
  return '';
}

/** Содержимое стартового экрана. */
export function startContent(mood) {
  return { title: T.title, greeting: seasonGreeting(mood), greetingFirst: false, lines: T.how };
}

/** Содержимое экрана конца игры: поражение без слова «Поражение», победа с поздравлением. */
export function endContent({ won, mood, round, score }) {
  const greeting = seasonGreeting(mood);
  if (won) {
    return {
      title: T.won,
      greeting: greeting || T.cheer,
      greetingFirst: true,
      lines: [mood ? T.wishWonNewYear : T.speech],
      stats: [T.finalScore(score)],
    };
  }
  return {
    title: T.revenge,
    greeting,
    greetingFirst: true,
    lines: [mood ? T.wishLostNewYear : T.wishLost],
    stats: [T.reached(round), T.finalScore(score)],
  };
}
