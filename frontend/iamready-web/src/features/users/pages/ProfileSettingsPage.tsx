import { zodResolver } from '@hookform/resolvers/zod';
import { useMutation } from '@tanstack/react-query';
import { Upload } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { Button, Card, Input, Select, useToast } from '../../../components/ui/UiPrimitives';
import { UserAvatar } from '../../../components/ui/UserAvatar';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useAuth } from '../../auth/AuthContext';
import { useI18n } from '../../../i18n/I18nContext';

interface ProfileFormValues {
  firstName: string;
  lastName: string;
  phoneNumber?: string;
  collegeDetails?: string;
  academicYear?: number;
  semester?: number;
}

export default function ProfileSettingsPage() {
  const { user, refreshUser } = useAuth();
  const { t, translateEnum } = useI18n();
  const { pushToast } = useToast();
  const fileRef = useRef<HTMLInputElement>(null);
  const [uploadingPhoto, setUploadingPhoto] = useState(false);

  const profileSchema = useMemo(
    () =>
      z.object({
        firstName: z.string().min(1, t('valFirstNameRequired')).max(100),
        lastName: z.string().min(1, t('valLastNameRequired')).max(100),
        phoneNumber: z.string().max(30).optional(),
        collegeDetails: z.string().max(250).optional(),
        academicYear: z.coerce.number().int().min(1).max(5).optional(),
        semester: z.coerce.number().int().min(1).max(2).optional(),
      }),
    [t],
  );

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<ProfileFormValues>({
    resolver: zodResolver(profileSchema) as never,
    defaultValues: {
      firstName: user?.firstName ?? '',
      lastName: user?.lastName ?? '',
      phoneNumber: user?.phoneNumber ?? '',
      collegeDetails: user?.studentProfile?.collegeDetails ?? user?.collegeDetails ?? '',
      academicYear: user?.studentProfile?.academicYear ?? 1,
      semester: user?.studentProfile?.semester ?? 1,
    },
  });

  const saveMutation = useMutation({
    mutationFn: async (values: ProfileFormValues) =>
      apiClient.put('/users/me/profile', {
        firstName: values.firstName,
        lastName: values.lastName,
        phoneNumber: values.phoneNumber || null,
        collegeDetails: values.collegeDetails || null,
        academicYear: user?.role === 'Student' ? values.academicYear : null,
        semester: user?.role === 'Student' ? values.semester : null,
      }),
    onSuccess: async () => {
      await refreshUser();
      pushToast(t('profileSavedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  async function handlePhotoUpload(file: File) {
    setUploadingPhoto(true);
    try {
      const form = new FormData();
      form.append('file', file);
      await apiClient.post('/users/me/photo', form);
      await refreshUser();
      pushToast(t('photoUpdatedToast'), 'success');
    } catch (err) {
      pushToast(parseApiError(err), 'error');
    } finally {
      setUploadingPhoto(false);
    }
  }

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('accountEyebrow')}
          </span>
          <h1 className="page-title">{t('profileTitle')}</h1>
          <p className="page-subtitle">{t('profileSubtitle')}</p>
        </div>
      </div>

      <Card>
        <div className="row-between" style={{ marginBottom: 20, paddingBottom: 16, borderBottom: '1px solid var(--border)' }}>
          <div className="row-gap">
            <UserAvatar
              firstName={user?.firstName}
              lastName={user?.lastName}
              photoUrl={user?.photoUrl}
              size={48}
              fontSize={16}
            />
            <div>
              <div style={{ fontWeight: 600 }}>
                {user?.firstName} {user?.lastName}
              </div>
              <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>
                {translateEnum(user?.role)} · {translateEnum(user?.status)}
              </div>
            </div>
          </div>

          <div>
            <input
              ref={fileRef}
              type="file"
              accept=".jpg,.jpeg,.png,.webp"
              hidden
              onChange={(e) => {
                const file = e.target.files?.[0];
                if (file) void handlePhotoUpload(file);
              }}
            />
            <Button variant="secondary" size="sm" loading={uploadingPhoto} onClick={() => fileRef.current?.click()}>
              <Upload size={14} />
              {t('uploadPhoto')}
            </Button>
          </div>
        </div>

        <form onSubmit={handleSubmit((v) => saveMutation.mutate(v))} className="stack-md">
          <div className="grid-2">
            <Input id="prof-first" label={t('firstName')} error={errors.firstName?.message} {...register('firstName')} />
            <Input id="prof-last" label={t('lastName')} error={errors.lastName?.message} {...register('lastName')} />
          </div>

          <div className="grid-2">
            <Input id="prof-email" label={t('emailAddress')} value={user?.email ?? ''} disabled />
            <Input id="prof-phone" label={t('phoneOptional')} error={errors.phoneNumber?.message} {...register('phoneNumber')} />
          </div>

          <div className="grid-2">
            <Input
              id="prof-college"
              label={t('collegeDetails')}
              error={errors.collegeDetails?.message}
              {...register('collegeDetails')}
            />
            {user?.role === 'Student' ? (
              <div className="grid-2">
                <Select id="prof-year" label={t('academicYear')} error={errors.academicYear?.message} {...register('academicYear')}>
                  <option value={1}>{t('yearLabel', { n: 1 })}</option>
                  <option value={2}>{t('yearLabel', { n: 2 })}</option>
                  <option value={3}>{t('yearLabel', { n: 3 })}</option>
                  <option value={4}>{t('yearLabel', { n: 4 })}</option>
                  <option value={5}>{t('yearLabel', { n: 5 })}</option>
                </Select>
                <Select id="prof-sem" label={t('semester')} error={errors.semester?.message} {...register('semester')}>
                  <option value={1}>{t('semesterLabel', { n: 1 })}</option>
                  <option value={2}>{t('semesterLabel', { n: 2 })}</option>
                </Select>
              </div>
            ) : null}
          </div>

          <div>
            <Button type="submit" loading={isSubmitting || saveMutation.isPending}>
              {t('saveChanges')}
            </Button>
          </div>
        </form>
      </Card>
    </div>
  );
}
