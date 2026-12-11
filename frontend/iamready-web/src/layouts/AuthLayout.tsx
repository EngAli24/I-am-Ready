import { Languages, Moon, Sun } from 'lucide-react';
import type { ReactNode } from 'react';
import { Button } from '../components/ui/UiPrimitives';
import { useTheme } from '../hooks/useTheme';
import { useI18n } from '../i18n/I18nContext';

export function AuthLayout({
  title,
  subtitle,
  children,
}: {
  title: string;
  subtitle: string;
  children: ReactNode;
}) {
  const { theme, toggleTheme } = useTheme();
  const { locale, toggleLocale, t } = useI18n();

  return (
    <div
      style={{
        minHeight: '100vh',
        background: 'var(--background)',
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        justifyContent: 'center',
        padding: '20px 16px 32px',
        gap: 20,
      }}
    >
      <div
        className="row-gap"
        style={{
          width: '100%',
          maxWidth: 460,
          justifyContent: 'flex-end',
        }}
      >
        <Button variant="secondary" size="sm" onClick={toggleLocale} aria-label={t('switchLanguage')}>
          <Languages size={14} />
          {locale === 'en' ? t('switchToArabic') : t('switchToEnglish')}
        </Button>
        <Button
          variant="secondary"
          size="sm"
          onClick={toggleTheme}
          aria-label={theme === 'dark' ? t('switchToLight') : t('switchToDark')}
        >
          {theme === 'dark' ? <Sun size={14} /> : <Moon size={14} />}
          {theme === 'dark' ? t('lightMode') : t('darkMode')}
        </Button>
      </div>

      <div style={{ width: '100%', maxWidth: 460 }}>
        <div className="row-gap" style={{ justifyContent: 'center', marginBottom: 24 }}>
          <div
            style={{
              width: 36,
              height: 36,
              borderRadius: 9,
              background: 'var(--primary)',
              color: 'var(--on-primary)',
              display: 'grid',
              placeItems: 'center',
              fontWeight: 700,
            }}
          >
            IR
          </div>
          <div>
            <div style={{ fontSize: 17, fontWeight: 700 }}>{t('brandName')}</div>
            <div style={{ fontSize: 10.5, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>
              {t('brandTagline')}
            </div>
          </div>
        </div>

        <div
          style={{
            background: 'var(--surface)',
            border: '1px solid var(--border)',
            borderRadius: 'var(--radius-lg)',
            padding: '28px 26px',
            boxShadow: 'var(--shadow-md)',
          }}
        >
          <h1 style={{ fontSize: 22, fontWeight: 700, marginBottom: 6 }}>{title}</h1>
          <p style={{ fontSize: 13, color: 'var(--text-secondary)', marginBottom: 22 }}>{subtitle}</p>
          {children}
        </div>
      </div>
    </div>
  );
}
