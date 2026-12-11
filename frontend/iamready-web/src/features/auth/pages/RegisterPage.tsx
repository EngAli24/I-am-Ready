import { zodResolver } from '@hookform/resolvers/zod';
import { useMemo, useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { Button, ErrorBanner, Input, Select } from '../../../components/ui/UiPrimitives';
import { useI18n } from '../../../i18n/I18nContext';
import { AuthLayout } from '../../../layouts/AuthLayout';
import { parseApiError } from '../../../services/apiClient';
import { useAuth } from '../AuthContext';

interface RegisterValues {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
  phoneNumber?: string;
  collegeDetails: string;
  academicYear: number;
  semester: number;
}

export default function RegisterPage() {
  const { registerStudent } = useAuth();
  const { t } = useI18n();
  const navigate = useNavigate();
  const [serverError, setServerError] = useState<string | null>(null);

  const registerSchema = useMemo(
    () =>
      z.object({
        firstName: z.string().min(1, t('valFirstNameRequired')).max(100),
        lastName: z.string().min(1, t('valLastNameRequired')).max(100),
        email: z.string().email(t('valValidEmail')),
        password: z
          .string()
          .min(8, t('valPasswordMin'))
          .regex(/[A-Z]/, t('valPasswordUpper'))
          .regex(/[a-z]/, t('valPasswordLower'))
          .regex(/[0-9]/, t('valPasswordDigit'))
          .regex(/[^a-zA-Z0-9]/, t('valPasswordSpecial')),
        phoneNumber: z.string().optional(),
        collegeDetails: z.string().min(2, t('valCollegeRequired')),
        academicYear: z.coerce.number().int().min(1).max(5),
        semester: z.coerce.number().int().min(1).max(2),
      }),
    [t],
  );

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<RegisterValues>({
    resolver: zodResolver(registerSchema) as never,
    defaultValues: { academicYear: 1, semester: 1 },
  });

  async function onSubmit(values: RegisterValues) {
    setServerError(null);
    try {
      await registerStudent(values);
      navigate('/app/student/overview', { replace: true });
    } catch (err) {
      setServerError(parseApiError(err));
    }
  }

  return (
    <AuthLayout title={t('createStudentTitle')} subtitle={t('createStudentSubtitle')}>
      <form onSubmit={handleSubmit(onSubmit)} className="stack-md" noValidate>
        {serverError ? <ErrorBanner message={serverError} /> : null}

        <div className="grid-2">
          <Input id="reg-first" label={t('firstName')} error={errors.firstName?.message} {...register('firstName')} />
          <Input id="reg-last" label={t('lastName')} error={errors.lastName?.message} {...register('lastName')} />
        </div>

        <Input id="reg-email" type="email" label={t('emailAddress')} error={errors.email?.message} {...register('email')} />

        <div className="grid-2">
          <Input
            id="reg-pass"
            type="password"
            label={t('password')}
            placeholder="StrongPass#2026"
            error={errors.password?.message}
            {...register('password')}
          />
          <Input id="reg-phone" label={t('phoneOptional')} error={errors.phoneNumber?.message} {...register('phoneNumber')} />
        </div>

        <Input
          id="reg-college"
          label={t('collegeDetails')}
          placeholder="Northstar University · Computer Science"
          error={errors.collegeDetails?.message}
          {...register('collegeDetails')}
        />

        <div className="grid-2">
          <Select id="reg-year" label={t('academicYear')} error={errors.academicYear?.message} {...register('academicYear')}>
            <option value={1}>{t('yearLabel', { n: 1 })}</option>
            <option value={2}>{t('yearLabel', { n: 2 })}</option>
            <option value={3}>{t('yearLabel', { n: 3 })}</option>
            <option value={4}>{t('yearLabel', { n: 4 })}</option>
            <option value={5}>{t('yearLabel', { n: 5 })}</option>
          </Select>

          <Select id="reg-sem" label={t('semester')} error={errors.semester?.message} {...register('semester')}>
            <option value={1}>{t('semesterLabel', { n: 1 })}</option>
            <option value={2}>{t('semesterLabel', { n: 2 })}</option>
          </Select>
        </div>

        <Button type="submit" loading={isSubmitting} style={{ width: '100%' }}>
          {t('createAccountBtn')}
        </Button>

        <p style={{ textAlign: 'center', fontSize: 13, color: 'var(--text-secondary)' }}>
          {t('alreadyHaveAccount')}{' '}
          <Link to="/login" style={{ color: 'var(--primary)', fontWeight: 600 }}>
            {t('signIn')}
          </Link>
        </p>
      </form>
    </AuthLayout>
  );
}
