import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { translations, type Locale, type TranslationKey } from './translations';

interface I18nContextValue {
  locale: Locale;
  dir: 'ltr' | 'rtl';
  isRtl: boolean;
  setLocale: (locale: Locale) => void;
  toggleLocale: () => void;
  t: (key: TranslationKey, vars?: Record<string, string | number>) => string;
  translateEnum: (value: string | null | undefined) => string;
  formatDate: (iso: string | null | undefined) => string;
  formatMinutesLabel: (minutes: number) => string;
  formatNumber: (value: number, fractionDigits?: number) => string;
  formatCurrency: (amount: number) => string;
}

const STORAGE_KEY = 'iamready.lang.v1';

const I18nContext = createContext<I18nContextValue | null>(null);

const ENUM_KEY_MAP: Record<string, TranslationKey> = {
  active: 'enumActive',
  inactive: 'enumInactive',
  pending: 'enumPending',
  approved: 'enumApproved',
  cancelled: 'enumCancelled',
  draft: 'enumDraft',
  submitted: 'enumSubmitted',
  underreview: 'enumUnderReview',
  accepted: 'enumAccepted',
  needsrevision: 'enumNeedsRevision',
  rejected: 'enumRejected',
  paid: 'enumPaid',
  failed: 'enumFailed',
  refunded: 'enumRefunded',
  expired: 'enumExpired',
  pendingpayment: 'enumPendingPayment',
  free: 'enumFree',
  premium: 'enumPremium',
  paused: 'enumPaused',
  ended: 'enumEnded',
  official: 'enumOfficial',
  practice: 'enumPractice',
  easy: 'enumEasy',
  medium: 'enumMedium',
  hard: 'enumHard',
  lecture: 'enumLecture',
  syllabus: 'enumSyllabus',
  pastexam: 'enumPastExam',
  reference: 'enumReference',
  codetemplate: 'enumCodeTemplate',
  student: 'roleStudent',
  instructor: 'roleInstructor',
  admin: 'roleAdmin',
  impression: 'enumImpression',
  click: 'enumClick',
  inprogress: 'enumInProgress',
};

export function I18nProvider({ children }: { children: ReactNode }) {
  const [locale, setLocaleState] = useState<Locale>(() => {
    try {
      const saved = window.localStorage.getItem(STORAGE_KEY);
      return saved === 'ar' ? 'ar' : 'en';
    } catch {
      return 'en';
    }
  });

  const dir: 'ltr' | 'rtl' = locale === 'ar' ? 'rtl' : 'ltr';

  useEffect(() => {
    document.documentElement.lang = locale;
    document.documentElement.dir = dir;
    try {
      window.localStorage.setItem(STORAGE_KEY, locale);
    } catch {
      // Ignore storage errors in restricted contexts
    }
  }, [locale, dir]);

  const setLocale = useCallback((next: Locale) => setLocaleState(next), []);
  const toggleLocale = useCallback(() => {
    setLocaleState((prev) => (prev === 'en' ? 'ar' : 'en'));
  }, []);

  const t = useCallback(
    (key: TranslationKey, vars?: Record<string, string | number>): string => {
      const dict = translations[locale] ?? translations.en;
      let text: string = dict[key] ?? translations.en[key] ?? key;
      if (vars) {
        for (const [k, v] of Object.entries(vars)) {
          text = text.replaceAll(`{{${k}}}`, String(v));
        }
      }
      return text;
    },
    [locale],
  );

  const translateEnum = useCallback(
    (value: string | null | undefined): string => {
      if (!value) return '—';
      const normalized = value.replace(/\s+/g, '').toLowerCase();
      const key = ENUM_KEY_MAP[normalized];
      return key ? t(key) : value;
    },
    [t],
  );

  const intlLocale = locale === 'ar' ? 'ar-EG' : 'en-US';

  const formatDate = useCallback(
    (iso: string | null | undefined): string => {
      if (!iso) return '—';
      return new Date(iso).toLocaleDateString(intlLocale, {
        month: 'short',
        day: 'numeric',
        year: 'numeric',
      });
    },
    [intlLocale],
  );

  const formatMinutesLabel = useCallback(
    (minutes: number): string => {
      const h = Math.floor(minutes / 60);
      const m = minutes % 60;
      if (locale === 'ar') {
        if (h === 0) return `${m} د`;
        if (m === 0) return `${h} س`;
        return `${h} س ${m} د`;
      }
      if (h === 0) return `${m}m`;
      if (m === 0) return `${h}h`;
      return `${h}h ${m}m`;
    },
    [locale],
  );

  const formatNumber = useCallback(
    (value: number, fractionDigits = 0): string =>
      value.toLocaleString(intlLocale, {
        minimumFractionDigits: fractionDigits,
        maximumFractionDigits: fractionDigits,
      }),
    [intlLocale],
  );

  const formatCurrency = useCallback(
    (amount: number): string => {
      const num = amount.toLocaleString(intlLocale, {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
      });
      return locale === 'ar' ? `${num} ج.م` : `EGP ${num}`;
    },
    [intlLocale, locale],
  );

  const value = useMemo<I18nContextValue>(
    () => ({
      locale,
      dir,
      isRtl: locale === 'ar',
      setLocale,
      toggleLocale,
      t,
      translateEnum,
      formatDate,
      formatMinutesLabel,
      formatNumber,
      formatCurrency,
    }),
    [locale, dir, setLocale, toggleLocale, t, translateEnum, formatDate, formatMinutesLabel, formatNumber, formatCurrency],
  );

  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>;
}

export function useOptionalI18n() {
  return useContext(I18nContext);
}

export function useI18n() {
  const ctx = useContext(I18nContext);
  if (!ctx) throw new Error('useI18n must be used within I18nProvider');
  return ctx;
}
