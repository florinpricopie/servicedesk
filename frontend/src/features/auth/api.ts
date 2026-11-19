import type { User } from './types';
import { request } from '../../shared/api/http';

export const authApi = {
  login: (email: string, password: string) => request<{ token: string; user: User }>('/api/auth/login', { method: 'POST', body: { email, password } }),
  me: (token: string) => request<User>('/api/auth/me', { token }),
};
