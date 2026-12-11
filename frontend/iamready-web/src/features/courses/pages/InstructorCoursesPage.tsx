import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BookOpen, Plus, Upload } from 'lucide-react';
import { useRef, useState } from 'react';
import {
  Badge,
  Button,
  Card,
  DataTable,
  EmptyState,
  ErrorBanner,
  Input,
  Modal,
  Select,
  Skeleton,
  StatusPill,
  Textarea,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { isSafeHttpUrl } from '../../../utils/formatters';
import { useI18n } from '../../../i18n/I18nContext';
import type {
  ChapterDto,
  ExerciseDto,
  InstructorDashboardDto,
  MaterialAccessLevel,
  MaterialDto,
  MaterialType,
  PagedResult,
  TagDto,
} from '../../../types/api';

export default function InstructorCoursesPage() {
  const { t, translateEnum } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [selectedCourseId, setSelectedCourseId] = useState('');

  const [chapterModal, setChapterModal] = useState(false);
  const [chNumber, setChNumber] = useState('1');
  const [chTitle, setChTitle] = useState('');

  const [matModal, setMatModal] = useState(false);
  const [matTitle, setMatTitle] = useState('');
  const [matChapterId, setMatChapterId] = useState('');
  const [matType, setMatType] = useState<MaterialType>('Lecture');
  const [matAccess, setMatAccess] = useState<MaterialAccessLevel>('Free');
  const [matUrl, setMatUrl] = useState('');
  const [matFile, setMatFile] = useState<File | null>(null);
  const matFileRef = useRef<HTMLInputElement | null>(null);
  const [matTagIds, setMatTagIds] = useState<string[]>([]);

  const [exModal, setExModal] = useState(false);
  const [exTitle, setExTitle] = useState('');
  const [exDesc, setExDesc] = useState('');
  const [exReq, setExReq] = useState('');
  const [exLang, setExLang] = useState('TypeScript');
  const [exStarter, setExStarter] = useState('');

  const { data: dash, isLoading, error, refetch } = useQuery({
    queryKey: ['dashboard', 'instructor'],
    queryFn: async () => (await apiClient.get<InstructorDashboardDto>('/dashboards/instructor')).data,
  });

  const activeCourseId = selectedCourseId || dash?.myCourses[0]?.id || '';

  const { data: chapters } = useQuery({
    queryKey: ['chapters', activeCourseId],
    queryFn: async () => (await apiClient.get<ChapterDto[]>(`/courses/${activeCourseId}/chapters`)).data,
    enabled: !!activeCourseId,
  });

  const { data: materials } = useQuery({
    queryKey: ['materials', 'instructor', activeCourseId],
    queryFn: async () => (await apiClient.get<PagedResult<MaterialDto>>(`/materials?courseId=${activeCourseId}&pageSize=50`)).data,
    enabled: !!activeCourseId,
  });

  const { data: exercises } = useQuery({
    queryKey: ['exercises', 'instructor', activeCourseId],
    queryFn: async () => (await apiClient.get<PagedResult<ExerciseDto>>(`/exercises?courseId=${activeCourseId}&pageSize=50`)).data,
    enabled: !!activeCourseId,
  });

  const { data: tags } = useQuery({
    queryKey: ['tags'],
    queryFn: async () => (await apiClient.get<TagDto[]>('/tags')).data,
  });

  const handleCreateChapter = () => {
    const chNum = Number(chNumber);
    if (!activeCourseId || !Number.isInteger(chNum) || chNum < 1 || !chTitle.trim()) {
      pushToast(t('chapterInvalidError'), 'error');
      return;
    }
    createChapterMutation.mutate();
  };

  const handleUploadMaterial = () => {
    const hasValidUrl = matUrl.trim().length > 0 && isSafeHttpUrl(matUrl.trim());
    if (!activeCourseId || !matTitle.trim() || (!matFile && !hasValidUrl)) {
      pushToast(t('materialInvalidError'), 'error');
      return;
    }
    uploadMaterialMutation.mutate();
  };

  const handleCreateExercise = () => {
    if (!activeCourseId || !exTitle.trim() || !exDesc.trim() || !exReq.trim()) {
      pushToast(t('exerciseInvalidError'), 'error');
      return;
    }
    createExerciseMutation.mutate();
  };

  const createChapterMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/chapters', { courseId: activeCourseId, number: Number(chNumber), title: chTitle.trim() }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['chapters', activeCourseId] });
      setChapterModal(false);
      setChTitle('');
      pushToast(t('chapterAddedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const uploadMaterialMutation = useMutation({
    mutationFn: async () => {
      const form = new FormData();
      form.append('courseId', activeCourseId);
      if (matChapterId) form.append('chapterId', matChapterId);
      form.append('title', matTitle);
      form.append('type', matType);
      form.append('accessLevel', matAccess);
      if (matFile) form.append('file', matFile);
      else if (matUrl.trim()) form.append('externalUrl', matUrl.trim());
      matTagIds.forEach((id) => form.append('tagIds', id));
      return apiClient.post('/materials', form);
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['materials'] });
      setMatModal(false);
      setMatTitle('');
      setMatUrl('');
      setMatFile(null);
      if (matFileRef.current) matFileRef.current.value = '';
      setMatTagIds([]);
      pushToast(t('materialUploadedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const createExerciseMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/exercises', {
        courseId: activeCourseId,
        title: exTitle,
        description: exDesc,
        requirements: exReq,
        defaultLanguage: exLang,
        starterCode: exStarter || null,
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['exercises'] });
      setExModal(false);
      setExTitle('');
      setExDesc('');
      setExReq('');
      setExStarter('');
      pushToast(t('exerciseCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (isLoading) return <Skeleton height={300} />;
  if (error || !dash) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navTeaching')}
          </span>
          <h1 className="page-title">{t('instructorCoursesTitle')}</h1>
          <p className="page-subtitle">{t('instructorCoursesSubtitle')}</p>
        </div>

        {dash.myCourses.length > 0 ? (
          <div style={{ minWidth: 260 }}>
            <Select value={activeCourseId} onChange={(e) => setSelectedCourseId(e.target.value)}>
              {dash.myCourses.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.code} · {c.title}
                </option>
              ))}
            </Select>
          </div>
        ) : null}
      </div>

      {!activeCourseId ? (
        <EmptyState icon={BookOpen} title={t('noAssignedCoursesTitle')} description={t('noAssignedCoursesDesc')} />
      ) : (
        <>
          <Card
            title={t('chapters')}
            action={
              <Button size="sm" onClick={() => setChapterModal(true)}>
                <Plus size={14} /> {t('addChapterBtn')}
              </Button>
            }
          >
            {!chapters || chapters.length === 0 ? (
              <p style={{ color: 'var(--text-secondary)' }}>{t('noChaptersMsg')}</p>
            ) : (
              <DataTable
                rowKey={(c) => c.id}
                data={chapters}
                columns={[
                  { key: 'num', header: '#', render: (c) => <span className="mono">{c.number}</span> },
                  { key: 'title', header: t('titleLabel'), render: (c) => <strong>{c.title}</strong> },
                  { key: 'mats', header: t('approvedMaterialsHeader'), align: 'right', render: (c) => c.materialCount },
                ]}
              />
            )}
          </Card>

          <Card
            title={t('courseMaterialsTitle')}
            action={
              <Button size="sm" onClick={() => setMatModal(true)}>
                <Upload size={14} /> {t('uploadMaterialBtn')}
              </Button>
            }
          >
            {!materials || materials.items.length === 0 ? (
              <p style={{ color: 'var(--text-secondary)' }}>{t('noMaterialsMsg')}</p>
            ) : (
              <DataTable
                rowKey={(m) => m.id}
                data={materials.items}
                columns={[
                  { key: 'title', header: t('titleLabel'), render: (m) => <strong>{m.title}</strong> },
                  { key: 'type', header: t('typeLabel'), render: (m) => <Badge>{translateEnum(m.type)}</Badge> },
                  { key: 'access', header: t('accessHeader'), render: (m) => <StatusPill status={m.accessLevel} /> },
                  { key: 'status', header: t('statusLabel'), render: (m) => <StatusPill status={m.status} /> },
                  { key: 'dl', header: t('downloadsHeader'), align: 'right', render: (m) => m.downloadCount },
                ]}
              />
            )}
          </Card>

          <Card
            title={t('programmingExercisesTitle')}
            action={
              <Button size="sm" onClick={() => setExModal(true)}>
                <Plus size={14} /> {t('addExerciseBtn')}
              </Button>
            }
          >
            {!exercises || exercises.items.length === 0 ? (
              <p style={{ color: 'var(--text-secondary)' }}>{t('noExercisesMsg')}</p>
            ) : (
              <DataTable
                rowKey={(e) => e.id}
                data={exercises.items}
                columns={[
                  { key: 'title', header: t('titleLabel'), render: (e) => <strong>{e.title}</strong> },
                  { key: 'lang', header: t('languageHeader'), render: (e) => <Badge>{e.defaultLanguage}</Badge> },
                  { key: 'subs', header: t('submissionsHeader'), align: 'right', render: (e) => e.submissionCount },
                ]}
              />
            )}
          </Card>
        </>
      )}

      <Modal open={chapterModal} title={t('addChapterModal')} onClose={() => setChapterModal(false)}>
        <div className="stack-md">
          <Input label={t('chapterNumberLabel')} type="number" min={1} value={chNumber} onChange={(e) => setChNumber(e.target.value)} />
          <Input label={t('chapterTitleLabel')} value={chTitle} onChange={(e) => setChTitle(e.target.value)} />
          <Button onClick={handleCreateChapter} loading={createChapterMutation.isPending}>
            {t('saveChapterBtn')}
          </Button>
        </div>
      </Modal>

      <Modal open={matModal} title={t('uploadMaterialModal')} onClose={() => setMatModal(false)}>
        <div className="stack-md">
          <Input label={t('titleLabel')} value={matTitle} onChange={(e) => setMatTitle(e.target.value)} />
          <div className="grid-2">
            <Select label={t('typeLabel')} value={matType} onChange={(e) => setMatType(e.target.value as MaterialType)}>
              <option value="Lecture">{t('enumLecture')}</option>
              <option value="Syllabus">{t('enumSyllabus')}</option>
              <option value="PastExam">{t('enumPastExam')}</option>
              <option value="Reference">{t('enumReference')}</option>
              <option value="CodeTemplate">{t('enumCodeTemplate')}</option>
            </Select>
            <Select label={t('accessLevelLabel')} value={matAccess} onChange={(e) => setMatAccess(e.target.value as MaterialAccessLevel)}>
              <option value="Free">{t('enumFree')}</option>
              <option value="Premium">{t('enumPremium')}</option>
            </Select>
          </div>
          <Select label={t('chapterOptionalLabel')} value={matChapterId} onChange={(e) => setMatChapterId(e.target.value)}>
            <option value="">{t('noSpecificChapter')}</option>
            {chapters?.map((ch) => (
              <option key={ch.id} value={ch.id}>
                {t('chapterOption', { n: ch.number, title: ch.title })}
              </option>
            ))}
          </Select>
          <Input label={t('externalUrlLabel')} value={matUrl} onChange={(e) => setMatUrl(e.target.value)} placeholder="https://..." />
          <div className="stack-sm">
            <span style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('orUploadFileHint')}</span>
            <input ref={matFileRef} type="file" onChange={(e) => setMatFile(e.target.files?.[0] ?? null)} />
          </div>
          {tags && tags.length > 0 ? (
            <div className="row-gap">
              {tags.map((tg) => {
                const active = matTagIds.includes(tg.id);
                return (
                  <Button
                    key={tg.id}
                    size="sm"
                    variant={active ? 'primary' : 'secondary'}
                    onClick={() => setMatTagIds((prev) => (active ? prev.filter((x) => x !== tg.id) : [...prev, tg.id]))}
                  >
                    {tg.name}
                  </Button>
                );
              })}
            </div>
          ) : null}
          <Button onClick={handleUploadMaterial} loading={uploadMaterialMutation.isPending}>
            {t('uploadMaterialBtn')}
          </Button>
        </div>
      </Modal>

      <Modal open={exModal} title={t('createExerciseModal')} onClose={() => setExModal(false)}>
        <div className="stack-md">
          <Input label={t('exerciseTitleLabel')} value={exTitle} onChange={(e) => setExTitle(e.target.value)} />
          <Select label={t('defaultLanguageLabel')} value={exLang} onChange={(e) => setExLang(e.target.value)}>
            <option value="TypeScript">TypeScript</option>
            <option value="C#">C#</option>
            <option value="Python">Python</option>
            <option value="JavaScript">JavaScript</option>
            <option value="Java">Java</option>
          </Select>
          <Textarea label={t('descriptionLabel')} value={exDesc} onChange={(e) => setExDesc(e.target.value)} />
          <Textarea label={t('requirementsLabel')} value={exReq} onChange={(e) => setExReq(e.target.value)} />
          <Textarea label={t('starterCodeOptionalLabel')} className="mono" value={exStarter} onChange={(e) => setExStarter(e.target.value)} />
          <Button onClick={handleCreateExercise} loading={createExerciseMutation.isPending}>
            {t('createExerciseBtn')}
          </Button>
        </div>
      </Modal>
    </div>
  );
}
