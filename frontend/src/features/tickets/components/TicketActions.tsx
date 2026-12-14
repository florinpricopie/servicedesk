import { Check, CheckCircle2, RotateCcw, CircleX, type LucideIcon } from 'lucide-react';
import { Button } from '../../../shared/ui/Button';
import { Spinner } from '../../../shared/ui/Spinner';
import type { TicketAction } from '../types';
import styles from './TicketActions.module.css';

const buttons = {
  assign: { label: 'Take request', Icon: Check },
  resolve: { label: 'Mark resolved', Icon: CheckCircle2 },
  reopen: { label: 'Reopen request', Icon: RotateCcw },
  cancel: { label: 'Cancel request', Icon: CircleX },
} satisfies Record<TicketAction, { label: string; Icon: LucideIcon }>;

type Props = {
  actions: readonly TicketAction[];
  pendingAction: TicketAction | null;
  sendingMessage: boolean;
  onUpdate: (action: TicketAction) => void;
};

export function TicketActions({ actions, pendingAction, sendingMessage, onUpdate }: Props) {
  if (!actions.length) return null;
  return (
    <div role="group" aria-label="Request actions" className={styles.actions}>
      {actions.map((action, index) => {
        const { Icon, label } = buttons[action];
        const busy = action === pendingAction;
        return (
          <Button key={action} variant={index === 0 ? 'primary' : 'secondary'}
            disabled={pendingAction !== null || sendingMessage} aria-busy={busy}
            onClick={() => onUpdate(action)}>
            {busy ? <Spinner /> : <Icon size={16} aria-hidden />}
            {label}
          </Button>
        );
      })}
    </div>
  );
}
