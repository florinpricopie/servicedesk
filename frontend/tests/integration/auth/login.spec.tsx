import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { LoginPage, type User } from '../../../src/features/auth';

afterEach(cleanup);

test('switching demo accounts clears a failed login and allows a new submission', async () => {
  const user: User = { id: 2, name: 'Demo', email: 'agent@example.com', role: 'Agent', credits: 0 };
  const http = vi.fn()
    .mockResolvedValueOnce(new Response(null, { status: 401 }))
    .mockResolvedValueOnce(Response.json({ token: 'session', user }));
  vi.stubGlobal('fetch', http);
  const onLogin = vi.fn();
  render(<LoginPage onLogin={onLogin} />);

  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  expect((await screen.findByRole('alert')).textContent).toBe('Incorrect email address or password.');
  expect(onLogin).not.toHaveBeenCalled();

  fireEvent.click(screen.getByRole('button', { name: 'Agent demo account' }));
  expect(screen.queryByRole('alert')).toBeNull();
  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  await waitFor(() => expect(onLogin).toHaveBeenCalledWith('session', user));
  expect(http).toHaveBeenLastCalledWith('/api/auth/login', expect.objectContaining({ method: 'POST' }));
  expect(JSON.parse(http.mock.lastCall![1].body).email).toBe(user.email);
});
