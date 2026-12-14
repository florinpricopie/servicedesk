import { useState } from 'react';
import { HttpError } from '../../../shared/api/errors';
import { displayError } from '../../../shared/utils/errors';
import { login } from '../api/login';
import type { User } from '../types';

export function useLogin(onLogin: (token: string, user: User) => void) {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function signIn(email: string, password: string) {
    if (loading) return;
    setLoading(true);
    setError('');
    try {
      const result = await login(email, password);
      onLogin(result.token, result.user);
    } catch (err) {
      setError(err instanceof HttpError && err.status === 401
        ? 'Incorrect email address or password.'
        : displayError(err));
    } finally {
      setLoading(false);
    }
  }

  return { signIn, loading, error, clearError: () => setError('') };
}
