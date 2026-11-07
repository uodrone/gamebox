// PKCE (RFC 7636): одноразовый verifier и его SHA-256-хеш для запроса кода авторизации.

export class Pkce {
  static random(bytes = 32): string {
    const data = new Uint8Array(bytes);
    crypto.getRandomValues(data);
    return Pkce.base64Url(data);
  }

  static async challenge(verifier: string): Promise<string> {
    const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(verifier));
    return Pkce.base64Url(new Uint8Array(digest));
  }

  static base64Url(data: Uint8Array): string {
    let s = '';
    data.forEach((b) => { s += String.fromCharCode(b); });
    return btoa(s).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  }
}
