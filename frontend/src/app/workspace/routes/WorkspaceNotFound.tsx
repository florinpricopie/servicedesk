import { useWorkspacePage } from '../useWorkspacePage';
import { Button } from '../../../shared/ui/Button';
import ui from '../../../shared/ui/ui.module.css';

export function WorkspaceNotFound() {
  const { navigation } = useWorkspacePage();
  return (
    <div className={ui['empty-state']}>
      <h1>Page not found</h1>
      <Button variant="secondary" onClick={navigation.showRequests}>Back to requests</Button>
    </div>
  );
}
