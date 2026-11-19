import styles from './PriorityLabel.module.css';
import { ArrowDownLeft, ArrowUpRight } from 'lucide-react';
import type { Priority } from '../types';

export function PriorityLabel({ priority }: { priority: Priority }) {
  return (
    <span className={`${styles['priority']} ${styles[`priority-${priority}`] ?? ''}`}>
      {priority === 'High' ? (
        <ArrowUpRight size={14} />
      ) : priority === 'Low' ? (
        <ArrowDownLeft size={14} />
      ) : (
        <span className={styles['priority-equal']}>=</span>
      )}
      {priority}
    </span>
  );
}
