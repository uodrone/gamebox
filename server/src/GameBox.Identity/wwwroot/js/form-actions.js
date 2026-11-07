// Кликабельные элементы — div с role="button" (стандарт проекта): отправка формы по щелчку, Enter и пробелу.
class FormActions {
  static init(root = document) {
    root.querySelectorAll('[data-submit]').forEach((el) => FormActions.bindSubmit(el));
    root.querySelectorAll('form').forEach((form) => FormActions.bindEnter(form));
  }

  static bindSubmit(el) {
    const form = el.closest('form');
    if (!form) return;
    el.addEventListener('click', () => FormActions.submit(form, el));
    el.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        FormActions.submit(form, el);
      }
    });
  }

  static bindEnter(form) {
    form.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' && e.target instanceof HTMLInputElement && e.target.type !== 'checkbox') {
        e.preventDefault();
        const action = form.querySelector('[data-submit]');
        FormActions.submit(form, action);
      }
    });
  }

  static submit(form, el) {
    if (form.dataset.sending === '1') return;
    if (el && el.dataset.handler) {
      const handler = document.createElement('input');
      handler.type = 'hidden';
      handler.name = 'handler';
      handler.value = el.dataset.handler;
      form.append(handler);
    }
    form.dataset.sending = '1';
    if (el) el.setAttribute('aria-disabled', 'true');
    form.submit();
  }
}

FormActions.init();
