import { useWorkspacePage } from '../useWorkspacePage';
import { NotificationsPage } from '../../../features/notifications';

export function NotificationsRoute() {
  const { modules, flows } = useWorkspacePage();
  return (
    <NotificationsPage
      notifications={modules.notifications.notifications}
      unread={modules.notifications.unread}
      onOpen={(item) => void flows.openNotification(item)}
    />
  );
}
