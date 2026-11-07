// Сборка для платформы GameBox: соло (как в CDN-версии) + сетевая дуэль + API платформы.
// Глобальное имя: SnowCraftPlatform. Соло-сборка snowcraft.min.js остаётся без сетевого кода.
import { mount as mountSolo, version } from '../index-core.js';
import { SnowCraftDuelGame } from './duel-game.js';
import { GameBoxApi } from './gamebox-api.js';
import { GameBoxApiError } from './gamebox-api-error.js';
import { NetProtocol } from './net-protocol.js';

export class SnowCraftPlatform {
  static version = version;
  static GameBoxApi = GameBoxApi;
  static GameBoxApiError = GameBoxApiError;
  static NetProtocol = NetProtocol;

  /** Соло против компьютера; options.onEvent получает { type: 'gameOver', run } для отправки результата. */
  static mountSolo(element, options = {}) {
    return mountSolo(element, options);
  }

  /** Сетевая дуэль по билету: options.wsUrl из GameBoxApi.wsUrl(ticket). */
  static mountDuel(element, options) {
    return new SnowCraftDuelGame(element, options);
  }
}
