// Тексты интерфейса (русский язык).
import { FINAL_ROUND } from './config.js';

export class GameText {
  static title = 'Снежная битва';
  static round = 'Раунд';
  static score = 'Очки';
  static foes = 'Соперники';
  static how = [
    'Выбери персонажа, нажми на левую кнопку мыши и потяни его по полю — держи кнопку, чтобы набрать силу броска.',
    'Отпусти кнопку — и снежок полетит в цель.',
    'Запомни, твой персонаж выбывает после 2 попаданий, соперник — после 3.',
    `Выбей всех противников и пройди ${FINAL_ROUND} раундов. Удачи!`,
  ];
  static play = 'Играть';
  static again = 'Играть снова';
  static paused = 'Пауза';
  static resume = 'Продолжить';
  static lost = 'Поражение';
  static won = 'Ты победил!';
  static pauseBtn = 'Пауза';
  static soundOn = 'Звук включён';
  static soundOff = 'Звук выключен';
  static canvasLabel = 'Игровое поле «Снежная битва»';
  static greetingBefore = 'С наступающим Новым годом!';
  static greetingAfter = 'С Новым годом!';
  static revenge = 'Реванш уже ждёт!';
  static roundWonLine = 'Снежки летят точно в цель! Играем дальше!';
  static wishLostNewYear = 'Снежки — дело случая, а победа — дело следующей попытки. Попробуй ещё раз, и удача обязательно улыбнется. С Новым годом!';
  static wishLost = 'Удача любит упорных: следующая партия обязательно получится.';
  static wishWonNewYear = 'Снежки — твоя новая суперсила. Пусть новый год принесет столько же побед и отличного настроения!';
  static cheer = 'Поздравляем, чемпион!';
  static speech = `${FINAL_ROUND} раундов позади, и ни один бросок не прошёл зря. Ты выстоял против десятков соперников и доказал: терпение, меткость и холодная голова побеждают любое число противников. Забирай это настроение с собой: любой вызов проходится так же, раунд за раундом, бросок за броском.`;

  static roundWon(n) {
    return `Раунд ${n} выигран!`;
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

  /**
   * Содержимое экрана конца игры: поражение без слова «Поражение», победа с поздравлением.
   * В новогодний сезон — новогодние тексты (поздравление уже внутри них, отдельного приветствия нет),
   * вне сезона — нейтральные.
   */
  static endContent({ won, mood, round, score }) {
    if (won) {
      return {
        title: GameText.won,
        greeting: mood ? '' : GameText.cheer,
        greetingFirst: true,
        lines: [mood ? GameText.wishWonNewYear : GameText.speech],
        stats: [GameText.finalScore(score)],
      };
    }
    return {
      title: GameText.revenge,
      greeting: '',
      greetingFirst: true,
      lines: [mood ? GameText.wishLostNewYear : GameText.wishLost],
      stats: [GameText.reached(round), GameText.finalScore(score)],
    };
  }
}
