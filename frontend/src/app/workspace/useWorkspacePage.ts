import { useOutletContext } from 'react-router';
import type { User } from '../../features/auth';
import type { ConversationAccess } from '../../features/chat';
import type { WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';
import type { WorkspaceFlows } from './workspaceFlows';

export type WorkspacePageContext = {
  user: User;
  modules: WorkspaceModules;
  navigation: WorkspaceNavigation;
  flows: WorkspaceFlows;
  chatAccess: ConversationAccess;
};

export function useWorkspacePage() {
  return useOutletContext<WorkspacePageContext>();
}
