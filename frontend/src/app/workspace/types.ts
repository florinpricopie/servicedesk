import type { User } from '../../features/auth/types';
import type { useApplicationSession } from '../session/useApplicationSession';

type Application = ReturnType<typeof useApplicationSession>;
export type WorkspaceModules = Application['modules'];
export type SessionScope = Application['scope'];
export type WorkspaceProps = {
  user: User;
  scope: SessionScope;
  modules: WorkspaceModules;
  onSignOut: () => void;
};
