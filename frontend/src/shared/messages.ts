// Протокол postMessage между страницей сайта-встройщика (загрузчик) и iframe игры (ТЗ 6).
// Все сообщения помечены полем gamebox: 1, чтобы не путаться с чужими сообщениями на странице.

/** События игры → сайт. */
export type GameToHostMessage =
  | { gamebox: 1; type: 'ready'; game: string }
  | { gamebox: 1; type: 'matchStart'; mode: string }
  | { gamebox: 1; type: 'matchEnd'; mode: string; won: boolean; draw?: boolean }
  | { gamebox: 1; type: 'result'; mode: string; score: number; round: number; verified: boolean }
  | { gamebox: 1; type: 'resize'; height: number }
  | { gamebox: 1; type: 'invite'; code: string };

/** Команды сайта → игра. */
export type HostToGameMessage =
  | { gamebox: 1; type: 'command'; command: 'start' | 'pause' }
  | { gamebox: 1; type: 'inviteLink'; code: string; url: string };

export class GameBoxMessages {
  static readonly ROOM_PARAM = 'sc_room';

  static isGameMessage(data: unknown): data is GameToHostMessage {
    return GameBoxMessages.isTagged(data) && typeof (data as { type?: unknown }).type === 'string';
  }

  static isHostMessage(data: unknown): data is HostToGameMessage {
    return GameBoxMessages.isTagged(data) && typeof (data as { type?: unknown }).type === 'string';
  }

  /** Код комнаты: только строчные латинские буквы и цифры фиксированной длины (как на сервере). */
  static isRoomCode(code: unknown): code is string {
    return typeof code === 'string' && /^[a-z2-9]{10}$/.test(code);
  }

  private static isTagged(data: unknown): boolean {
    return typeof data === 'object' && data !== null && (data as { gamebox?: unknown }).gamebox === 1;
  }
}
