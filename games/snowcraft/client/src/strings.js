// Тексты интерфейса (русский язык).
import { FINAL_ROUND } from './config.js';

export class GameText {
  static title = 'Снежная битва';
  static round = 'Раунд';
  static score = 'Очки';
  static foes = 'Соперники';
  static how = [
    'Нажми на своего мальчика, потяни его по полю и держи кнопку: сила броска растёт.',
    'Отпусти кнопку — бросок. Твой мальчик выбывает со 2-го попадания, соперник — с 3-го.',
    `Выбей всех мальчиков компьютера и пройди ${FINAL_ROUND} раундов.`,
  ];
  static play = 'Играть';
  static again = 'Играть снова';
  static paused = 'Пауза';
  static resume = 'Продолжить';
  static lost = 'Поражение';
  static won = 'Победа!';
  static pauseBtn = 'Пауза';
  static soundOn = 'Звук включён';
  static soundOff = 'Звук выключен';
  static canvasLabel = 'Игровое поле «Снежная битва»';
  static greetingBefore = 'С наступающим Новым годом!';
  static greetingAfter = 'С Новым годом!';
  static revenge = 'Реванш уже ждёт!';
  static wishLostNewYear = 'Пусть в новом году удача будет на вашей стороне.';
  static wishLost = 'Удача любит упорных: следующая партия обязательно получится.';
  static wishWonNewYear = 'Пусть и в новом году всё получается с первого броска!';
  static cheer = 'Поздравляем, чемпион!';
  static speech = `${FINAL_ROUND} раундов позади, и ни один бросок не прошёл зря. Ты выстоял против десятков соперников и доказал: терпение, меткость и холодная голова побеждают любое число противников. Забирай это настроение с собой: любой вызов проходится так же, раунд за раундом, бросок за броском.`;

  static roundWon(n) {
    return `Раунд ${n} выигран!`;
  }

  /** «мальчик / мальчика / мальчиков» по числу. */
  static boys(m) {
    if (m % 10 === 1 && m % 100 !== 11) return 'мальчик';
    if (m % 10 >= 2 && m % 10 <= 4 && (m % 100 < 12 || m % 100 > 14)) return 'мальчика';
    return 'мальчиков';
  }

  static roundNext(m) {
    return `Дальше: у компьютера ${m} ${GameText.boys(m)}`;
  }

  static reached(r) {
    return `Дошёл до раунда ${r} из ${FINAL_ROUND}`;
  }

  static finalScore(s) {
    return `Очки: ${s}`;
  }

  /** Новогоднее приветствие по сезону либо пустая строка. */
  static seasonGreeting(mood) {
    if (mood === 'before') return GameText.greetingBefore;
    if (mood === 'after') return GameText.greetingAfter;
    return '';
  }

  /** Содержимое стартового экрана. */
  static startContent(mood) {
    return { title: GameText.title, greeting: GameText.seasonGreeting(mood), greetingFirst: false, lines: GameText.how };
  }

  /** Содержимое экрана конца игры: поражение без слова «Поражение», победа с поздравлением. */
  static endContent({ won, mood, round, score }) {
    const greeting = GameText.seasonGreeting(mood);
    if (won) {
      return {
        title: GameText.won,
        greeting: greeting || GameText.cheer,
        greetingFirst: true,
        lines: [mood ? GameText.wishWonNewYear : GameText.speech],
        stats: [GameText.finalScore(score)],
      };
    }
    return {
      title: GameText.revenge,
      greeting,
      greetingFirst: true,
      lines: [mood ? GameText.wishLostNewYear : GameText.wishLost],
      stats: [GameText.reached(round), GameText.finalScore(score)],
    };
  }
}
