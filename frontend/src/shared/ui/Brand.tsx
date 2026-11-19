import styles from './Brand.module.css';
import { LifeBuoy } from 'lucide-react';

export function Brand() {
  return (
    <div className={styles.brand}>
      <span className={styles['brand-mark']}><LifeBuoy size={21} strokeWidth={2.4} aria-hidden /></span>
      <span>service<span>desk</span></span>
    </div>
  );
}
