// Ошибка Identity Server с машинным кодом (popup_blocked, network, invalid_grant…).

export class IdentityError extends Error {
  constructor(readonly code: string, message: string) {
    super(message);
  }
}
