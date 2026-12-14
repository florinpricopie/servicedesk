import { displayError } from '../../shared/utils/errors.js';

type Operations = {
  markAsRead: () => Promise<boolean>;
  canNavigate: () => boolean;
  showTicket: () => void;
  reportError: (message: string) => void;
};

export async function openNotification(ops: Operations) {
  try {
    if (await ops.markAsRead() && ops.canNavigate()) ops.showTicket();
  } catch (error) {
    if (ops.canNavigate()) ops.reportError(displayError(error));
  }
}
