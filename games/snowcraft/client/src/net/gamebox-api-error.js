// Ошибка API платформы: HTTP-статус и код ошибки сервера.

export class GameBoxApiError extends Error {
  constructor(status, code, message) {
    super(message || code);
    this.status = status;
    this.code = code;
  }
}
