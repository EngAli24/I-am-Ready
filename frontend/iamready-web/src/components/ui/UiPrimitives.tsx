import {
  AlertCircle,
  CheckCircle2,
  Clock,
  Info,
  X,
  XCircle,
  type LucideIcon,
} from 'lucide-react';
import {
  createContext,
  forwardRef,
  useCallback,
  useContext,
  useEffect,
  useState,
  type ButtonHTMLAttributes,
  type InputHTMLAttributes,
  type ReactNode,
  type SelectHTMLAttributes,
  type TextareaHTMLAttributes,
} from 'react';
import styles from './UiPrimitives.module.css';
import { useOptionalI18n } from '../../i18n/I18nContext';

export function Card({
  children,
  className = '',
  title,
  subtitle,
  action,
}: {
  children: ReactNode;
  className?: string;
  title?: string;
  subtitle?: string;
  action?: ReactNode;
}) {
  return (
    <section className={`${styles.card} ${className}`}>
      {title || action ? (
        <div className={styles.cardHeader}>
          <div>
            {title ? <h2 className={styles.cardTitle}>{title}</h2> : null}
            {subtitle ? <p className={styles.cardSubtitle}>{subtitle}</p> : null}
          </div>
          {action ? <div>{action}</div> : null}
        </div>
      ) : null}
      {children}
    </section>
  );
}

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary' | 'danger' | 'ghost';
  size?: 'md' | 'sm';
  loading?: boolean;
}

export function Button({
  variant = 'primary',
  size = 'md',
  loading = false,
  children,
  className = '',
  disabled,
  type = 'button',
  ...rest
}: ButtonProps) {
  const i18n = useOptionalI18n();
  const variantClass =
    variant === 'primary'
      ? styles.btnPrimary
      : variant === 'secondary'
        ? styles.btnSecondary
        : variant === 'danger'
          ? styles.btnDanger
          : styles.btnGhost;

  const sizeClass = size === 'sm' ? styles.btnSm : '';

  return (
    <button
      type={type}
      className={`${styles.btn} ${variantClass} ${sizeClass} ${className}`}
      disabled={disabled || loading}
      {...rest}
    >
      {loading ? (i18n?.t('working') ?? 'Working...') : children}
    </button>
  );
}

export const Input = forwardRef<
  HTMLInputElement,
  InputHTMLAttributes<HTMLInputElement> & { label?: string; error?: string }
>(({ label, error, id, className = '', ...rest }, ref) => (
  <div className={styles.field}>
    {label ? (
      <label className={styles.label} htmlFor={id}>
        {label}
      </label>
    ) : null}
    <input ref={ref} id={id} className={`${styles.input} ${className}`} {...rest} />
    {error ? <span className={styles.fieldError}>{error}</span> : null}
  </div>
));
Input.displayName = 'Input';

export const Select = forwardRef<
  HTMLSelectElement,
  SelectHTMLAttributes<HTMLSelectElement> & { label?: string; error?: string }
>(({ label, error, id, className = '', children, ...rest }, ref) => (
  <div className={styles.field}>
    {label ? (
      <label className={styles.label} htmlFor={id}>
        {label}
      </label>
    ) : null}
    <select ref={ref} id={id} className={`${styles.select} ${className}`} {...rest}>
      {children}
    </select>
    {error ? <span className={styles.fieldError}>{error}</span> : null}
  </div>
));
Select.displayName = 'Select';

export const Textarea = forwardRef<
  HTMLTextAreaElement,
  TextareaHTMLAttributes<HTMLTextAreaElement> & { label?: string; error?: string }
>(({ label, error, id, className = '', ...rest }, ref) => (
  <div className={styles.field}>
    {label ? (
      <label className={styles.label} htmlFor={id}>
        {label}
      </label>
    ) : null}
    <textarea ref={ref} id={id} className={`${styles.textarea} ${className}`} {...rest} />
    {error ? <span className={styles.fieldError}>{error}</span> : null}
  </div>
));
Textarea.displayName = 'Textarea';

export type BadgeTone = 'neutral' | 'primary' | 'success' | 'warning' | 'danger';

export function Badge({
  tone = 'neutral',
  icon: Icon,
  children,
}: {
  tone?: BadgeTone;
  icon?: LucideIcon;
  children: ReactNode;
}) {
  const toneClass =
    tone === 'primary'
      ? styles.badgePrimary
      : tone === 'success'
        ? styles.badgeSuccess
        : tone === 'warning'
          ? styles.badgeWarning
          : tone === 'danger'
            ? styles.badgeDanger
            : styles.badgeNeutral;
  return (
    <span className={`${styles.badge} ${toneClass}`}>
      {Icon ? <Icon size={12} aria-hidden="true" /> : null}
      {children}
    </span>
  );
}

export function StatusPill({ status }: { status: string }) {
  const i18n = useOptionalI18n();
  const label = i18n ? i18n.translateEnum(status) : status;
  const normalized = status.toLowerCase();
  if (['active', 'approved', 'accepted', 'paid', 'submitted', 'free'].includes(normalized)) {
    const tone: BadgeTone = normalized === 'submitted' ? 'primary' : normalized === 'free' ? 'neutral' : 'success';
    const Icon = normalized === 'submitted' ? Clock : normalized === 'free' ? Info : CheckCircle2;
    return (
      <Badge tone={tone} icon={Icon}>
        {label}
      </Badge>
    );
  }
  if (['pending', 'pendingpayment', 'underreview', 'draft', 'needsrevision', 'inprogress', 'paused', 'premium'].includes(normalized)) {
    const tone: BadgeTone = normalized === 'premium' ? 'primary' : 'warning';
    return (
      <Badge tone={tone} icon={Clock}>
        {label}
      </Badge>
    );
  }
  return (
    <Badge tone="danger" icon={XCircle}>
      {label}
    </Badge>
  );
}

export function ProgressBar({ value, tone = 'primary' }: { value: number; tone?: 'primary' | 'success' }) {
  const clamped = Math.max(0, Math.min(100, value));
  return (
    <div className={styles.progressTrack} role="progressbar" aria-valuenow={clamped} aria-valuemin={0} aria-valuemax={100}>
      <div
        className={`${styles.progressFill} ${tone === 'success' ? styles.progressFillSuccess : ''}`}
        style={{ width: `${clamped}%` }}
      />
    </div>
  );
}

export function Modal({
  open,
  title,
  onClose,
  wide = false,
  children,
}: {
  open: boolean;
  title: string;
  onClose: () => void;
  wide?: boolean;
  children: ReactNode;
}) {
  const i18n = useOptionalI18n();
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);

  if (!open) return null;
  return (
    <div className={styles.modalBackdrop} role="dialog" aria-modal="true" aria-label={title} onClick={onClose}>
      <div className={`${styles.modalDialog} ${wide ? styles.modalWide : ''}`} onClick={(e) => e.stopPropagation()}>
        <div className="row-between" style={{ marginBottom: 16 }}>
          <h2 className={styles.cardTitle} style={{ fontSize: 18 }}>
            {title}
          </h2>
          <Button variant="ghost" size="sm" onClick={onClose} aria-label={i18n?.t('closeModal') ?? 'Close modal'}>
            <X size={16} />
          </Button>
        </div>
        {children}
      </div>
    </div>
  );
}

export function ConfirmDialog({
  open,
  title,
  message,
  confirmLabel,
  danger = false,
  loading = false,
  onConfirm,
  onCancel,
}: {
  open: boolean;
  title: string;
  message: string;
  confirmLabel?: string;
  danger?: boolean;
  loading?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  const i18n = useOptionalI18n();
  return (
    <Modal open={open} title={title} onClose={onCancel}>
      <p style={{ color: 'var(--text-secondary)', marginBottom: 20 }}>{message}</p>
      <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
        <Button variant="secondary" onClick={onCancel} disabled={loading}>
          {i18n?.t('cancel') ?? 'Cancel'}
        </Button>
        <Button variant={danger ? 'danger' : 'primary'} onClick={onConfirm} loading={loading}>
          {confirmLabel ?? i18n?.t('confirm') ?? 'Confirm'}
        </Button>
      </div>
    </Modal>
  );
}

export function EmptyState({
  icon: Icon = Info,
  title,
  description,
  action,
}: {
  icon?: LucideIcon;
  title: string;
  description: string;
  action?: ReactNode;
}) {
  return (
    <div className={styles.emptyState}>
      <Icon size={28} color="var(--text-muted)" aria-hidden="true" />
      <strong style={{ fontSize: 15 }}>{title}</strong>
      <p style={{ color: 'var(--text-secondary)', maxWidth: 420 }}>{description}</p>
      {action ? <div style={{ marginTop: 6 }}>{action}</div> : null}
    </div>
  );
}

export function ErrorBanner({ message, onRetry }: { message: string; onRetry?: () => void }) {
  const i18n = useOptionalI18n();
  return (
    <div className={styles.errorBanner} role="alert">
      <div className="row-gap">
        <AlertCircle size={18} aria-hidden="true" />
        <span>{message}</span>
      </div>
      {onRetry ? (
        <Button variant="secondary" size="sm" onClick={onRetry}>
          {i18n?.t('retry') ?? 'Retry'}
        </Button>
      ) : null}
    </div>
  );
}

export function Skeleton({ height = 72 }: { height?: number }) {
  return <div className="skeleton" style={{ height, width: '100%' }} />;
}

export interface ColumnDef<T> {
  key: string;
  header: string;
  align?: 'left' | 'right';
  render: (row: T) => ReactNode;
}

export function DataTable<T>({
  columns,
  data,
  rowKey,
}: {
  columns: ColumnDef<T>[];
  data: T[];
  rowKey: (row: T) => string;
}) {
  return (
    <div className={styles.tableWrap}>
      <table className={styles.table}>
        <thead>
          <tr>
            {columns.map((c) => (
              <th key={c.key} style={{ textAlign: c.align === 'right' ? 'end' : 'start' }}>
                {c.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {data.map((row) => (
            <tr key={rowKey(row)}>
              {columns.map((c) => (
                <td key={c.key} style={{ textAlign: c.align === 'right' ? 'end' : 'start' }}>
                  {c.render(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface ToastItem {
  id: number;
  tone: 'success' | 'error' | 'info';
  message: string;
}

const ToastContext = createContext<{
  pushToast: (message: string, tone?: 'success' | 'error' | 'info') => void;
} | null>(null);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const pushToast = useCallback((message: string, tone: 'success' | 'error' | 'info' = 'info') => {
    const id = Date.now() + Math.random();
    setToasts((prev) => [...prev, { id, tone, message }]);
    window.setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 4000);
  }, []);

  return (
    <ToastContext.Provider value={{ pushToast }}>
      {children}
      <div className={styles.toastContainer} aria-live="polite">
        {toasts.map((t) => (
          <div key={t.id} className={styles.toast}>
            {t.tone === 'success' ? (
              <CheckCircle2 size={16} color="var(--success)" />
            ) : t.tone === 'error' ? (
              <AlertCircle size={16} color="var(--danger)" />
            ) : (
              <Info size={16} color="var(--primary)" />
            )}
            <span style={{ flex: 1 }}>{t.message}</span>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast must be used within ToastProvider');
  return ctx;
}
