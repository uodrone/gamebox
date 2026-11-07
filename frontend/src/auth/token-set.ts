// Токены игрока от Identity Server и разобранные из access-токена claims.

export interface TokenResponse {
  access_token: string;
  refresh_token?: string;
  expires_in?: number;
  error?: string;
  error_description?: string;
}

export interface PlayerTokens {
  token: string;
  refreshToken: string | null;
  playerId: string;
  nick: string;
  isGuest: boolean;
  expiresAt: string;
}

export class TokenSet {
  /** Ответ /connect/token → токены игрока (claims sub, name, player_type из JWT). */
  static fromResponse(r: TokenResponse): PlayerTokens {
    const claims = TokenSet.claims(r.access_token);
    const exp = typeof claims.exp === 'number' ? claims.exp * 1000 : Date.now() + (r.expires_in ?? 900) * 1000;
    return {
      token: r.access_token,
      refreshToken: r.refresh_token ?? null,
      playerId: String(claims.sub ?? ''),
      nick: String(claims.name ?? ''),
      isGuest: claims.player_type !== 'account',
      expiresAt: new Date(exp).toISOString(),
    };
  }

  static claims(jwt: string): Record<string, unknown> {
    const part = jwt.split('.')[1] ?? '';
    const json = atob(part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '='));
    const bytes = Uint8Array.from(json, (c) => c.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>;
  }

  static isFresh(t: PlayerTokens | null, marginMs = 60_000): t is PlayerTokens {
    return t !== null && Date.parse(t.expiresAt) - Date.now() > marginMs;
  }
}
