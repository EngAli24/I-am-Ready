import { zodResolver } from '@hookform/resolvers/zod';
import { useMemo, useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { Button, ErrorBanner, Input } from '../../../components/ui/UiPrimitives';
import { useI18n } from '../../../i18n/I18nContext';
import { AuthLayout } from '../../../layouts/AuthLayout';
import { parseApiError } from '../../../services/apiClient';
import { useAuth } from '../AuthContext';

interface LoginValues {
  email: string;
  password: string;
}

export default function LoginPage() {
  const { login } = useAuth();
  const { t } = useI18n();
  const navigate = useNavigate();
  const [serverError, setServerError] = useState<string | null>(null);

  const loginSchema = useMemo(
    () =>
      z.object({
        email: z.string().email(t('valValidEmail')),
        password: z.string().min(1, t('valPasswordRequired')),
      }),
    [t],
  );

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({ resolver: zodResolver(loginSchema) });

  async function onSubmit(values: LoginValues) {
    setServerError(null);
    try {
      await login(values.email, values.password);
      navigate('/app', { replace: true });
    } catch (err) {
      setServerError(parseApiError(err));
    }
  }

  return (
    <AuthLayout title={t('welcomeBack')} subtitle={t('loginSubtitle')}>
      <form onSubmit={handleSubmit(onSubmit)} className="stack-md" noValidate>
        {serverError ? <ErrorBanner message={serverError} /> : null}

        <Input
          id="login-email"
          type="email"
          label={t('emailAddress')}
          placeholder="student@iamready.local"
          error={errors.email?.message}
          {...register('email')}
        />

        <Input
          id="login-password"
          type="password"
          label={t('password')}
          placeholder="••••••••"
          error={errors.password?.message}
          {...register('password')}
        />

        <Button type="submit" loading={isSubmitting} style={{ width: '100%' }}>
          {t('signIn')}
        </Button>

        <p style={{ textAlign: 'center', fontSize: 13, color: 'var(--text-secondary)' }}>
          {t('newStudent')}{' '}
          <Link to="/register" style={{ color: 'var(--primary)', fontWeight: 600 }}>
            {t('createAccountLink')}
          </Link>
        </p>
      </form>
    </AuthLayout>
  );
}
