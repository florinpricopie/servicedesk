import { useCallback, useEffect, useRef, useState } from 'react';
import { getCurrentUser } from '../api/getCurrentUser';
import type { User } from '../types';
import { tokenExpiration } from '../model/jwt';

const TOKEN_KEY = 'servicedesk_token';
const MAX_TIMEOUT_MS = 2_147_483_647;

export function useSession(onSessionEnded: () => void) {
  const [token, setToken] = useState(() => localStorage.getItem(TOKEN_KEY) ?? '');
  const currentToken = useRef(token);
  const [user, setUser] = useState<User | null>(null);
  const [authLoading, setAuthLoading] = useState(!!token);

  const signOut = useCallback(() => {
    currentToken.current = '';
    localStorage.removeItem(TOKEN_KEY);
    setToken('');
    setUser(null);
    onSessionEnded();
  }, [onSessionEnded]);

  useEffect(() => {
    if (!token) { setAuthLoading(false); return; }
    let alive = true;
    getCurrentUser(token)
      .then((me) => { if (alive && currentToken.current === token) setUser(me); })
      .catch(() => { if (alive && currentToken.current === token) signOut(); })
      .finally(() => { if (alive && currentToken.current === token) setAuthLoading(false); });
    return () => { alive = false; };
  }, [token, signOut]);

  useEffect(() => {
    if (!token) return;
    const expiresAt = tokenExpiration(token);
    if (expiresAt === null) return;

    let timeout: number | undefined;
    const checkExpiration = () => {
      if (currentToken.current !== token) return;
      const remaining = expiresAt - Date.now();
      if (remaining <= 0) { signOut(); return; }
      timeout = window.setTimeout(checkExpiration, Math.min(remaining, MAX_TIMEOUT_MS));
    };
    checkExpiration();
    return () => window.clearTimeout(timeout);
  }, [token, signOut]);

  const login = useCallback((newToken: string, account: User) => {
    currentToken.current = newToken;
    localStorage.setItem(TOKEN_KEY, newToken);
    setUser(account);
    setToken(newToken);
  }, []);

  return { token, user, authLoading, login, signOut };
}
