import { useState, type FormEvent } from 'react';
import { Check, Eye, EyeOff } from 'lucide-react';
import { HttpError } from '../../shared/api/errors';
import { Brand } from '../../shared/ui/Brand';
import { Button } from '../../shared/ui/Button';
import { Spinner } from '../../shared/ui/Spinner';
import ui from '../../shared/ui/ui.module.css';
import { displayError } from '../../shared/utils/errors';
import { authApi } from './api';
import type { User } from './types';
import styles from './LoginPage.module.css';

const demoAccounts = [
  { role: 'Client', email: 'client@example.com', password: 'Client123!' },
  { role: 'Agent', email: 'agent@example.com', password: 'Agent123!' },
];

export function LoginPage({ onLogin }: { onLogin: (token: string, user: User) => void }) {
  const [email, setEmail] = useState(demoAccounts[0].email);
  const [password, setPassword] = useState(demoAccounts[0].password);
  const [showPassword, setShowPassword] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function signIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (loading) return;

    setLoading(true);
    setError('');
    try {
      const result = await authApi.login(email, password);
      onLogin(result.token, result.user);
    } catch (err) {
      setError(err instanceof HttpError && err.status === 401
        ? 'Incorrect email address or password.'
        : displayError(err));
    } finally {
      setLoading(false);
    }
  }

  function selectDemoAccount(account: (typeof demoAccounts)[number]) {
    setEmail(account.email);
    setPassword(account.password);
    setShowPassword(false);
    setError('');
  }

  return (
    <main className={styles.page}>
      <div className={styles.layout}>
        <Brand />
        <section className={styles.card} aria-labelledby="login-title">
          <h1 id="login-title">Sign in</h1>

          <form className={styles.form} onSubmit={signIn} onChange={() => setError('')}>
            <div className={styles.field}>
              <label htmlFor="login-email">Email address</label>
              <input
                id="login-email"
                name="email"
                type="email"
                autoComplete="username"
                autoCapitalize="none"
                spellCheck={false}
                required
                readOnly={loading}
                value={email}
                onChange={(event) => setEmail(event.target.value)}
              />
            </div>
            <div className={styles.field}>
              <label htmlFor="login-password">Password</label>
              <div className={styles.password}>
                <input
                  id="login-password"
                  name="password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  autoCapitalize="none"
                  spellCheck={false}
                  required
                  readOnly={loading}
                  value={password}
                  onChange={(event) => setPassword(event.target.value)}
                />
                <button
                  type="button"
                  className={styles.togglePassword}
                  aria-controls="login-password"
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  onClick={() => setShowPassword((visible) => !visible)}
                >
                  {showPassword ? <EyeOff size={19} aria-hidden /> : <Eye size={19} aria-hidden />}
                </button>
              </div>
            </div>

            {error && <div role="alert" className={ui.alert}>{error}</div>}
            <Button type="submit" className={styles.submit} disabled={loading}>
              {loading ? <><Spinner /> Signing in…</> : 'Sign in'}
            </Button>
          </form>

          <div className={styles.demo} role="group" aria-labelledby="demo-title">
            <h2 id="demo-title">Demo accounts</h2>
            <div className={styles.demoActions}>
              {demoAccounts.map((account) => {
                const selected = account.email === email && account.password === password;

                return (
                  <Button
                    key={account.role}
                    variant="secondary"
                    className={styles.demoButton}
                    aria-label={`${account.role} demo account`}
                    aria-pressed={selected}
                    disabled={loading}
                    onClick={() => selectDemoAccount(account)}
                  >
                    {account.role}
                    {selected && <Check size={15} aria-hidden />}
                  </Button>
                );
              })}
            </div>
          </div>
        </section>
      </div>
    </main>
  );
}
