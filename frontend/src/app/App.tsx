import { useCallback, useRef } from 'react';
import { Navigate, Route, Routes, useLocation, useNavigate } from 'react-router';
import { LoginPage } from '../features/auth';
import { Spinner } from '../shared/ui/Spinner';
import { loginDestination, routes } from './routes';
import { useApplicationSession } from './session/useApplicationSession';
import { Workspace } from './workspace/Workspace';
import { RequestsRoute } from './workspace/routes/RequestsRoute';
import { RequestRoute } from './workspace/routes/RequestRoute';
import { NotificationsRoute } from './workspace/routes/NotificationsRoute';
import { WorkspaceNotFound } from './workspace/routes/WorkspaceNotFound';
import styles from './App.module.css';

function App() {
  const { pathname, search, hash, state } = useLocation();
  const navigate = useNavigate();
  // Checkout callbacks are also session dependencies, so keep their identity stable across routes.
  const router = useRef({ navigate, state });
  router.current = { navigate, state };
  const replaceCheckoutUrl = useCallback((url: string) => {
    void router.current.navigate(url, { replace: true, state: router.current.state });
  }, []);
  const { auth, scope, modules } = useApplicationSession(pathname + search + hash, replaceCheckoutUrl);
  if (auth.authLoading) return <div className={styles['center-screen']}><Spinner /></div>;

  const user = auth.token ? auth.user : null;
  const urlSuffix = { search, hash };

  function signOut() {
    auth.signOut();
    // Session reset consumes the checkout parameters before we leave the workspace.
    const { search, hash } = window.location;
    void navigate({ pathname: routes.login, search, hash }, { replace: true });
  }

  return (
    <Routes>
      <Route path="/" element={<Navigate replace to={{ pathname: user ? routes.requests : routes.login, ...urlSuffix }} />} />
      <Route path={routes.login} element={user
        ? <Navigate replace to={{ pathname: loginDestination(state), ...urlSuffix }} />
        : <LoginPage onLogin={auth.login} />}
      />
      <Route element={user
        ? <Workspace key={scope.epoch} user={user} scope={scope} modules={modules} onSignOut={signOut} />
        : <Navigate replace to={{ pathname: routes.login, ...urlSuffix }} state={{ returnPath: pathname }} />}
      >
        <Route path={routes.requests} element={<RequestsRoute />} />
        <Route path={routes.request} element={<RequestRoute />} />
        <Route path={routes.notifications} element={<NotificationsRoute />} />
        <Route path="*" element={<WorkspaceNotFound />} />
      </Route>
    </Routes>
  );
}
export default App;
