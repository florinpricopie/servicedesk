import styles from './NewTicketModal.module.css';
import ui from '../../../shared/ui/ui.module.css';
import { useState, type FormEvent } from 'react';
import { ArrowRight, X } from 'lucide-react';
import { Button } from '../../../shared/ui/Button';
import type { NewTicket, Priority } from '../types';
import { Spinner } from '../../../shared/ui/Spinner';

type Props = { onClose: () => void; onSubmit: (ticket: NewTicket) => void; creating: boolean; error: string };

export function NewTicketModal({ onClose, onSubmit, creating, error }: Props) {
  const [form, setForm] = useState<NewTicket>({ title: '', description: '', category: 'General', priority: 'Medium' });
  const submit = (event: FormEvent) => {
    event.preventDefault();
    onSubmit(form);
  };
  return (
    <div
      className={styles['modal-backdrop']}
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <div role="dialog" aria-modal="true" aria-labelledby="new-title" className={styles['modal']}>
        <div className={styles['modal-head']}>
          <div>
            <span className={ui['eyebrow']}>LET'S GET THIS SORTED</span>
            <h2 id="new-title">New support request</h2>
            <p>Tell us what you need help with and we'll take it from there.</p>
          </div>
          <button className={ui['icon-button']} aria-label="Close" onClick={onClose}>
            <X size={20} />
          </button>
        </div>
        <form onSubmit={submit}>
          <label>
            Subject
            <input
              autoFocus
              required
              minLength={3}
              maxLength={120}
              placeholder="A short summary of your issue"
              value={form.title}
              onChange={(e) => setForm({ ...form, title: e.target.value })}
            />
          </label>
          <label>
            Description
            <textarea
              required
              minLength={3}
              maxLength={4000}
              rows={5}
              placeholder="Share a few details so we can help you faster..."
              value={form.description}
              onChange={(e) => setForm({ ...form, description: e.target.value })}
            />
          </label>
          <div className={styles['form-row']}>
            <label>
              Category
              <select value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })}>
                <option>General</option>
                <option>Technical</option>
                <option>Billing</option>
                <option>Account</option>
              </select>
            </label>
            <label>
              Priority
              <select
                value={form.priority}
                onChange={(e) => setForm({ ...form, priority: e.target.value as Priority })}
              >
                <option>Low</option>
                <option>Medium</option>
                <option>High</option>
              </select>
            </label>
          </div>
          {error && (
            <div role="alert" className={ui['alert']}>
              {error}
            </div>
          )}
          <div className={styles['modal-actions']}>
            <Button variant="secondary" onClick={onClose}>
              Cancel
            </Button>
            <Button type="submit" disabled={creating} aria-busy={creating}>
              Create request {creating ? <Spinner /> : <ArrowRight size={16} />}
            </Button>
          </div>
        </form>
      </div>
    </div>
  );
}
