import { cpp } from '@codemirror/lang-cpp';
import { java } from '@codemirror/lang-java';
import { javascript } from '@codemirror/lang-javascript';
import { python } from '@codemirror/lang-python';
import { oneDark } from '@codemirror/theme-one-dark';
import CodeMirror from '@uiw/react-codemirror';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Code2, Send, Upload } from 'lucide-react';
import { useMemo, useRef, useState } from 'react';
import {
  Badge,
  Button,
  Card,
  DataTable,
  EmptyState,
  ErrorBanner,
  Select,
  Skeleton,
  StatusPill,
  Textarea,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { useTheme } from '../../../hooks/useTheme';
import { useI18n } from '../../../i18n/I18nContext';
import { apiClient, parseApiError } from '../../../services/apiClient';
import type { ExerciseDto, PagedResult, SubmissionDetail, SubmissionSummary } from '../../../types/api';

function getLanguageExtension(lang: string) {
  switch (lang) {
    case 'TypeScript':
      return javascript({ typescript: true, jsx: true });
    case 'JavaScript':
      return javascript({ jsx: true });
    case 'Python':
      return python();
    case 'Java':
      return java();
    case 'C#':
    case 'C++':
    default:
      return cpp();
  }
}

export default function PracticalWorkPage() {
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const { theme } = useTheme();
  const { t, formatDate } = useI18n();

  const [selectedExerciseId, setSelectedExerciseId] = useState('');
  const [language, setLanguage] = useState<string | null>(null);
  const [sourceCode, setSourceCode] = useState<string | null>(null);
  const [notes, setNotes] = useState('');
  const [codeFile, setCodeFile] = useState<File | null>(null);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const { data: exercises, isLoading, error, refetch } = useQuery({
    queryKey: ['exercises'],
    queryFn: async () => (await apiClient.get<PagedResult<ExerciseDto>>('/exercises?pageSize=50')).data,
  });

  const { data: submissions } = useQuery({
    queryKey: ['submissions', 'my'],
    queryFn: async () => (await apiClient.get<PagedResult<SubmissionSummary>>('/submissions/my?pageSize=100')).data,
  });

  const activeExercise = exercises?.items.find((e) => e.id === selectedExerciseId) ?? exercises?.items[0];
  const latestForExercise = submissions?.items.find((s) => s.exerciseId === activeExercise?.id);

  const { data: latestDetail } = useQuery({
    queryKey: ['submissions', 'detail', latestForExercise?.id],
    queryFn: async () => (await apiClient.get<SubmissionDetail>(`/submissions/${latestForExercise!.id}`)).data,
    enabled: !!latestForExercise?.id,
  });

  const effectiveLanguage = language ?? activeExercise?.defaultLanguage ?? 'TypeScript';
  const effectiveSourceCode = sourceCode ?? activeExercise?.starterCode ?? '';

  const editorExtensions = useMemo(() => [getLanguageExtension(effectiveLanguage)], [effectiveLanguage]);

  const handleSubmit = () => {
    if (!activeExercise) {
      pushToast(t('selectExerciseFirstError'), 'error');
      return;
    }
    if (!effectiveSourceCode.trim() && !codeFile) {
      pushToast(t('emptySubmissionError'), 'error');
      return;
    }
    if (codeFile && codeFile.size > 1_048_576) {
      pushToast(t('fileTooLargeError'), 'error');
      return;
    }
    submitMutation.mutate();
  };

  const downloadSubmissionFile = async (submissionId: string, filename = 'submission') => {
    try {
      const response = await apiClient.get<Blob>(`/submissions/${submissionId}/file`, { responseType: 'blob' });
      const url = URL.createObjectURL(response.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = filename;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      pushToast(parseApiError(err), 'error');
    }
  };

  const submitMutation = useMutation({
    mutationFn: async () => {
      if (!activeExercise) throw new Error(t('selectExerciseFirstError'));
      const form = new FormData();
      form.append('exerciseId', activeExercise.id);
      form.append('language', effectiveLanguage);
      if (effectiveSourceCode.trim()) form.append('sourceCode', effectiveSourceCode);
      if (notes.trim()) form.append('notes', notes.trim());
      if (codeFile) form.append('file', codeFile);
      return (await apiClient.post<SubmissionDetail>('/submissions', form)).data;
    },
    onSuccess: (sub) => {
      qc.invalidateQueries({ queryKey: ['submissions'] });
      qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
      setCodeFile(null);
      if (fileInputRef.current) fileInputRef.current.value = '';
      setNotes('');
      pushToast(t('submissionSuccessToast', { n: sub.attemptNumber }), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (isLoading) return <Skeleton height={360} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  const latestReview = latestDetail?.reviews[0];

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('practicalEyebrow')}
          </span>
          <h1 className="page-title">{activeExercise?.title ?? t('practicalTitle')}</h1>
          <p className="page-subtitle">{activeExercise?.description ?? t('practicalSubtitle')}</p>
        </div>

        {exercises && exercises.items.length > 0 ? (
          <div style={{ minWidth: 260 }}>
            <Select
              aria-label={t('selectExerciseAria')}
              value={activeExercise?.id ?? ''}
              onChange={(e) => {
                const ex = exercises.items.find((x) => x.id === e.target.value);
                setSelectedExerciseId(e.target.value);
                if (ex) {
                  setLanguage(ex.defaultLanguage || 'TypeScript');
                  setSourceCode(ex.starterCode || '');
                }
              }}
            >
              {exercises.items.map((ex) => (
                <option key={ex.id} value={ex.id}>
                  {ex.courseCode} · {ex.title}
                </option>
              ))}
            </Select>
          </div>
        ) : null}
      </div>

      {!activeExercise ? (
        <EmptyState
          icon={Code2}
          title={t('noExercisesTitle')}
          description={t('noExercisesDesc')}
        />
      ) : (
        <Card
          title={t('programmingExercise')}
          subtitle={`${activeExercise.courseCode} · ${activeExercise.requirements}`}
          action={
            <Select
              aria-label={t('programmingLanguageAria')}
              value={effectiveLanguage}
              onChange={(e) => setLanguage(e.target.value)}
            >
              <option value="TypeScript">TypeScript</option>
              <option value="C#">C#</option>
              <option value="Python">Python</option>
              <option value="JavaScript">JavaScript</option>
              <option value="Java">Java</option>
              <option value="C++">C++</option>
            </Select>
          }
        >
          <div className="stack-md">
            <div
              dir="ltr"
              role="region"
              aria-label={t('sourceCodeEditor')}
              data-testid="codemirror-wrapper"
              style={{
                borderRadius: 'var(--radius-md)',
                border: '1px solid var(--border)',
                overflow: 'hidden',
                background: 'var(--background)',
              }}
            >
              <CodeMirror
                value={effectiveSourceCode}
                height="260px"
                theme={theme === 'dark' ? oneDark : 'light'}
                extensions={editorExtensions}
                basicSetup={{
                  lineNumbers: true,
                  highlightActiveLine: true,
                  foldGutter: true,
                  autocompletion: false,
                }}
                onChange={(val) => setSourceCode(val)}
              />
            </div>

            <div className="row-between">
              <label className="row-gap" style={{ fontSize: 12.5, color: 'var(--text-secondary)', cursor: 'pointer' }}>
                <Upload size={14} />
                <span>{codeFile ? codeFile.name : t('attachSourceFile')}</span>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept=".cs,.ts,.tsx,.js,.jsx,.py,.java,.cpp,.c,.h,.txt,.md,.zip"
                  hidden
                  onChange={(e) => {
                    const picked = e.target.files?.[0] ?? null;
                    if (picked && picked.size > 1_048_576) {
                      pushToast(t('fileTooLargeError'), 'error');
                      e.target.value = '';
                      setCodeFile(null);
                      return;
                    }
                    setCodeFile(picked);
                  }}
                />
              </label>
              {codeFile ? (
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => {
                    setCodeFile(null);
                    if (fileInputRef.current) fileInputRef.current.value = '';
                  }}
                >
                  {t('clearFile')}
                </Button>
              ) : null}
            </div>

            <Textarea
              id="prac-notes"
              label={t('notesForInstructor')}
              placeholder={t('notesPlaceholder')}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
            />

            <div className="grid-2">
              <div
                style={{
                  padding: '12px 14px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--border)',
                  background: 'var(--surface-secondary)',
                }}
              >
                <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginBottom: 6 }}>{t('submissionStatus')}</div>
                {latestForExercise ? (
                  <div className="row-gap">
                    <StatusPill status={latestForExercise.status} />
                    <Badge>{t('attemptLabel', { n: latestForExercise.attemptNumber })}</Badge>
                  </div>
                ) : (
                  <span style={{ fontSize: 13, color: 'var(--text-secondary)' }}>{t('notSubmittedYet')}</span>
                )}
              </div>

              <div
                style={{
                  padding: '12px 14px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--border)',
                  background: 'var(--surface-secondary)',
                }}
              >
                <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginBottom: 6 }}>{t('instructorReview')}</div>
                {latestReview ? (
                  <div className="stack-sm" style={{ gap: 3 }}>
                    <div className="row-gap">
                      <strong className="tabular-nums">{t('scoreLabel', { score: latestReview.score })}</strong>
                      <StatusPill status={latestReview.resultStatus} />
                    </div>
                    <span style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{latestReview.comments}</span>
                  </div>
                ) : (
                  <span style={{ fontSize: 13, color: 'var(--text-secondary)' }}>{t('awaitingReview')}</span>
                )}
              </div>
            </div>

            <div className="row-gap">
              <Button loading={submitMutation.isPending} onClick={handleSubmit}>
                <Send size={14} />
                {t('submitWork')}
              </Button>
              {latestDetail?.hasUploadedFile ? (
                <Button
                  variant="secondary"
                  onClick={() => downloadSubmissionFile(latestDetail.id, latestDetail.originalFileName || 'submission')}
                >
                  {t('downloadSubmissionFile')}
                </Button>
              ) : null}
            </div>
          </div>
        </Card>
      )}

      {submissions && submissions.items.length > 0 ? (
        <Card title={t('submissionHistory')}>
          <DataTable
            rowKey={(r) => r.id}
            data={submissions.items}
            columns={[
              { key: 'ex', header: t('exerciseHeader'), render: (r) => <strong>{r.exerciseTitle}</strong> },
              { key: 'course', header: t('courseLabel'), render: (r) => <span className="mono">{r.courseCode}</span> },
              { key: 'lang', header: t('languageHeader'), render: (r) => <Badge>{r.language}</Badge> },
              { key: 'attempt', header: t('attemptHeader'), render: (r) => `#${r.attemptNumber}` },
              { key: 'status', header: t('statusLabel'), render: (r) => <StatusPill status={r.status} /> },
              {
                key: 'score',
                header: t('scoreHeader'),
                align: 'right',
                render: (r) => (r.latestScore !== null && r.latestScore !== undefined ? `${r.latestScore}%` : '—'),
              },
              { key: 'date', header: t('submittedHeader'), render: (r) => formatDate(r.submittedAtUtc) },
            ]}
          />
        </Card>
      ) : null}
    </div>
  );
}
