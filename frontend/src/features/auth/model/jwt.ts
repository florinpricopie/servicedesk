// This is only used to schedule client-side cleanup. The server validates the token.
export function tokenExpiration(token: string): number | null {
  const payload = token.split('.')[1];
  if (!payload) return null;

  try {
    const base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
    const binary = atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='));
    const json = new TextDecoder().decode(Uint8Array.from(binary, (character) => character.charCodeAt(0)));
    const data: unknown = JSON.parse(json);
    if (typeof data !== 'object' || data === null || !('exp' in data) || typeof data.exp !== 'number') return null;
    const expiresAt = data.exp * 1000;
    return Number.isFinite(expiresAt) ? expiresAt : null;
  } catch {
    return null;
  }
}
