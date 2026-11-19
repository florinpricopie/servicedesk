import styles from './Spinner.module.css';
import { LoaderCircle } from 'lucide-react';

export function Spinner() { return <LoaderCircle className={styles['spin']} size={19} />; }
