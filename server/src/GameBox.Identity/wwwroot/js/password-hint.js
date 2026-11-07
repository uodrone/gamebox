// Клиентская проверка пароля (ТЗ 5): то же регулярное выражение, что в ТЗ; строже сервера — пробел не считается спецсимволом.
class PasswordPolicyHint {
  static PATTERN = /^(?=.*\p{Ll})(?=.*\p{Lu})(?=.*\d)(?=.*[^\p{L}\d\s]).{8,128}$/u;

  static init(root = document) {
    root.querySelectorAll('[data-password-policy]').forEach((input) => PasswordPolicyHint.bind(input));
  }

  static bind(input) {
    const update = () => {
      const ok = input.value === '' || PasswordPolicyHint.PATTERN.test(input.value);
      input.setAttribute('aria-invalid', String(!ok));
      input.setCustomValidity(ok ? '' : 'Пароль не соответствует требованиям');
    };
    input.addEventListener('input', update);
    update();
  }
}

PasswordPolicyHint.init();
