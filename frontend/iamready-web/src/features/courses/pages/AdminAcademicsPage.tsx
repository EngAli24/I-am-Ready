import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  DataTable,
  ErrorBanner,
  Input,
  Modal,
  Select,
  Skeleton,
  Textarea,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { CourseSummary, PagedResult, TrackSummary, UserSummary } from '../../../types/api';

export default function AdminAcademicsPage() {
  const { t } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const [trackModal, setTrackModal] = useState(false);
  const [tName, setTName] = useState('');
  const [tDesc, setTDesc] = useState('');
  const [tCat, setTCat] = useState('Core track');

  const [courseModal, setCourseModal] = useState(false);
  const [cTrackId, setCTrackId] = useState('');
  const [cCode, setCCode] = useState('');
  const [cTitle, setCTitle] = useState('');
  const [cDesc, setCDesc] = useState('');
  const [cCredits, setCCredits] = useState('3');
  const [cYear, setCYear] = useState('1');
  const [cSem, setCSem] = useState('1');
  const [cInstId, setCInstId] = useState('');
  const [deleteTrackTarget, setDeleteTrackTarget] = useState<TrackSummary | null>(null);

  const { data: tracks, isLoading: tl, error: te, refetch } = useQuery({
    queryKey: ['tracks', 'admin'],
    queryFn: async () => (await apiClient.get<PagedResult<TrackSummary>>('/tracks?pageSize=50')).data,
  });

  const { data: courses, isLoading: cl } = useQuery({
    queryKey: ['courses', 'admin'],
    queryFn: async () => (await apiClient.get<PagedResult<CourseSummary>>('/courses?pageSize=50')).data,
  });

  const { data: instructors } = useQuery({
    queryKey: ['users', 'instructors'],
    queryFn: async () => (await apiClient.get<PagedResult<UserSummary>>('/users?role=Instructor&pageSize=50')).data,
  });

  const createTrackMutation = useMutation({
    mutationFn: async () => apiClient.post('/tracks', { name: tName, description: tDesc, categoryLabel: tCat }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['tracks'] });
      setTrackModal(false);
      setTName('');
      setTDesc('');
      pushToast(t('trackCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const deleteTrackMutation = useMutation({
    mutationFn: async (id: string) => apiClient.delete(`/tracks/${id}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['tracks'] });
      setDeleteTrackTarget(null);
      pushToast(t('trackDeletedToast'), 'info');
    },
    onError: (err) => {
      setDeleteTrackTarget(null);
      pushToast(parseApiError(err), 'error');
    },
  });

  const handleCreateTrack = () => {
    if (!tName.trim() || !tCat.trim() || !tDesc.trim()) {
      pushToast(t('trackInvalidError'), 'error');
      return;
    }
    createTrackMutation.mutate();
  };

  const handleCreateCourse = () => {
    const cr = Number(cCredits);
    const resolvedTrackId = cTrackId || tracks?.items[0]?.id;
    if (!resolvedTrackId || !cCode.trim() || !cTitle.trim() || !cDesc.trim() || !Number.isFinite(cr) || cr <= 0) {
      pushToast(t('courseInvalidError'), 'error');
      return;
    }
    createCourseMutation.mutate();
  };

  const createCourseMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/courses', {
        trackId: cTrackId || tracks?.items[0]?.id,
        code: cCode,
        title: cTitle,
        description: cDesc,
        creditHours: Number(cCredits),
        estimatedMinutes: 360,
        academicYear: Number(cYear),
        semester: Number(cSem),
        instructorIds: cInstId ? [cInstId] : [],
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['courses'] });
      qc.invalidateQueries({ queryKey: ['tracks'] });
      setCourseModal(false);
      setCCode('');
      setCTitle('');
      setCDesc('');
      pushToast(t('courseCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (tl || cl) return <Skeleton height={320} />;
  if (te) return <ErrorBanner message={parseApiError(te)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('academicStructureEyebrow')}
          </span>
          <h1 className="page-title">{t('adminAcademicsTitle')}</h1>
          <p className="page-subtitle">{t('adminAcademicsSubtitle')}</p>
        </div>
        <div className="row-gap">
          <Button variant="secondary" onClick={() => setTrackModal(true)}>
            <Plus size={14} /> {t('newTrackBtn')}
          </Button>
          <Button onClick={() => setCourseModal(true)}>
            <Plus size={14} /> {t('newCourseBtn')}
          </Button>
        </div>
      </div>

      <Card title={t('tracksTitle')}>
        <DataTable
          rowKey={(tr) => tr.id}
          data={tracks?.items ?? []}
          columns={[
            { key: 'name', header: t('trackLabel'), render: (tr) => <strong>{tr.name}</strong> },
            { key: 'cat', header: t('categoryHeader'), render: (tr) => <Badge>{tr.categoryLabel}</Badge> },
            { key: 'cnt', header: t('coursesHeader'), align: 'right', render: (tr) => tr.courseCount },
            {
              key: 'del',
              header: '',
              align: 'right',
              render: (tr) => (
                <Button size="sm" variant="ghost" onClick={() => setDeleteTrackTarget(tr)} aria-label={t('delete')}>
                  <Trash2 size={14} color="var(--danger)" />
                </Button>
              ),
            },
          ]}
        />
      </Card>

      <Card title={t('coursesTitle')}>
        <DataTable
          rowKey={(c) => c.id}
          data={courses?.items ?? []}
          columns={[
            { key: 'code', header: t('codeLabel'), render: (c) => <Badge tone="primary">{c.code}</Badge> },
            { key: 'title', header: t('titleLabel'), render: (c) => <strong>{c.title}</strong> },
            { key: 'track', header: t('trackLabel'), render: (c) => c.trackName },
            { key: 'yr', header: t('termHeader'), render: (c) => `${t('yearLabel', { n: c.academicYear })} · ${t('semesterLabel', { n: c.semester })}` },
            { key: 'cr', header: t('creditsHeader'), align: 'right', render: (c) => c.creditHours },
            { key: 'enr', header: t('studentsHeader'), align: 'right', render: (c) => c.enrolledStudentsCount },
          ]}
        />
      </Card>

      <Modal open={trackModal} title={t('createTrackModal')} onClose={() => setTrackModal(false)}>
        <div className="stack-md">
          <Input label={t('trackNameLabel')} value={tName} onChange={(e) => setTName(e.target.value)} />
          <Input label={t('categoryLabel')} value={tCat} onChange={(e) => setTCat(e.target.value)} />
          <Textarea label={t('descriptionLabel')} value={tDesc} onChange={(e) => setTDesc(e.target.value)} />
          <Button onClick={handleCreateTrack} loading={createTrackMutation.isPending}>
            {t('saveTrackBtn')}
          </Button>
        </div>
      </Modal>

      <Modal open={courseModal} title={t('createCourseModal')} onClose={() => setCourseModal(false)}>
        <div className="stack-md">
          <Select label={t('trackLabel')} value={cTrackId || tracks?.items[0]?.id || ''} onChange={(e) => setCTrackId(e.target.value)}>
            {tracks?.items.map((tr) => (
              <option key={tr.id} value={tr.id}>
                {tr.name}
              </option>
            ))}
          </Select>
          <div className="grid-2">
            <Input label={t('courseCodeLabel')} placeholder="CS305" value={cCode} onChange={(e) => setCCode(e.target.value)} />
            <Input label={t('creditHours')} type="number" step="0.5" value={cCredits} onChange={(e) => setCCredits(e.target.value)} />
          </div>
          <Input label={t('courseTitleLabel')} value={cTitle} onChange={(e) => setCTitle(e.target.value)} />
          <Textarea label={t('descriptionLabel')} value={cDesc} onChange={(e) => setCDesc(e.target.value)} />
          <div className="grid-3">
            <Select label={t('yearInputLabel')} value={cYear} onChange={(e) => setCYear(e.target.value)}>
              {[1, 2, 3, 4, 5].map((y) => (
                <option key={y} value={y}>
                  {t('yearLabel', { n: y })}
                </option>
              ))}
            </Select>
            <Select label={t('semesterInputLabel')} value={cSem} onChange={(e) => setCSem(e.target.value)}>
              <option value={1}>{t('semesterLabel', { n: 1 })}</option>
              <option value={2}>{t('semesterLabel', { n: 2 })}</option>
            </Select>
            <Select label={t('instructorInputLabel')} value={cInstId} onChange={(e) => setCInstId(e.target.value)}>
              <option value="">{t('unassignedOption')}</option>
              {instructors?.items.map((i) => (
                <option key={i.id} value={i.id}>
                  {i.firstName} {i.lastName}
                </option>
              ))}
            </Select>
          </div>
          <Button onClick={handleCreateCourse} loading={createCourseMutation.isPending}>
            {t('saveCourseBtn')}
          </Button>
        </div>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTrackTarget)}
        danger
        title={t('deleteTrackModal')}
        message={t('deleteTrackConfirmMsg', { name: deleteTrackTarget?.name ?? '' })}
        confirmLabel={t('delete')}
        loading={deleteTrackMutation.isPending}
        onCancel={() => setDeleteTrackTarget(null)}
        onConfirm={() => {
          if (deleteTrackTarget) deleteTrackMutation.mutate(deleteTrackTarget.id);
        }}
      />
    </div>
  );
}
