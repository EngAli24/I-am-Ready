import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, FileCode2 } from 'lucide-react';
import { useState } from 'react';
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
import { useI18n } from '../../../i18n/I18nContext';
import type { PagedResult, ReviewResultStatus, SubmissionDetail, SubmissionSummary } from '../../../types/api';

export default function InstructorSubmissionsPage() {
  const qc = useQueryClient();
  const { t, formatDate } = useI18n();
  const { pushToast } = useToast();
  const [statusFilter, setStatusFilter] = useState('');
  const [activeId, setActiveId] = useState<string | null>(null);
  const [score, setScore] = useState('90');
  const [resultStatus, setResultStatus] = useState<ReviewResultStatus>('Accepted');
  const [comments, setComments] = useState('');

  const { data: queue, isLoading, error, refetch } = useQuery({
    queryKey: ['submissions', 'queue', statusFilter],
    queryFn: async () => {
      const p = new URLSearchParams({ pageSize: '50' });
      if (statusFilter) p.set('status', statusFilter);
      return (await apiClient.get<PagedResult<SubmissionSummary>>(`/submissions?${p.toString()}`)).data;
    },
  });

  const { data: detail } = useQuery({
    queryKey: ['submissions', 'detail', activeId],
    queryFn: async () => (await apiClient.get<SubmissionDetail>(`/submissions/${activeId}`)).data,
    enabled: !!activeId,
  });

  const startReviewMutation = useMutation({
    mutationFn: async (id: string) => apiClient.patch(`/submissions/${id}/start-review`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['submissions'] });
      pushToast(t('markedUnderReviewToast'), 'info');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const handleSubmitReview = () => {
    const numericScore = Number(score);
    if (!activeId || !Number.isFinite(numericScore) || numericScore < 0 || numericScore > 100 || !comments.trim()) {
      pushToast(t('reviewInvalidError'), 'error');
      return;
    }
    submitReviewMutation.mutate();
  };

  const submitReviewMutation = useMutation({
    mutationFn: async () => {
      if (!activeId) return;
      return apiClient.post('/reviews', {
        submissionId: activeId,
        score: Number(score),
        comments: comments.trim(),
        resultStatus,
      });
    },
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['submissions'] });
      qc.invalidateQueries({ queryKey: ['dashboard', 'instructor'] });
      setActiveId(null);
      setComments('');
      pushToast(t('reviewSavedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  async function downloadUploadedFile(sub: SubmissionDetail) {
    try {
      const res = await apiClient.get(`/submissions/${sub.id}/file`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = sub.originalFileName || `submission-${sub.attemptNumber}.txt`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      pushToast(parseApiError(err), 'error');
    }
  }

  if (isLoading) return <Skeleton height={300} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navAssessment')}
          </span>
          <h1 className="page-title">{t('submissionsReviewTitle')}</h1>
          <p className="page-subtitle">{t('submissionsReviewSubtitle')}</p>
        </div>
        <div style={{ minWidth: 200 }}>
          <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">{t('allStatuses')}</option>
            <option value="Submitted">{t('enumSubmitted')}</option>
            <option value="UnderReview">{t('enumUnderReview')}</option>
            <option value="Accepted">{t('enumAccepted')}</option>
            <option value="NeedsRevision">{t('enumNeedsRevision')}</option>
            <option value="Rejected">{t('enumRejected')}</option>
          </Select>
        </div>
      </div>

      {!queue || queue.items.length === 0 ? (
        <EmptyState icon={FileCode2} title={t('noSubmissionsFoundTitle')} description={t('noSubmissionsFoundDesc')} />
      ) : (
        <Card>
          <DataTable
            rowKey={(s) => s.id}
            data={queue.items}
            columns={[
              { key: 'student', header: t('studentLabel'), render: (s) => <strong>{s.studentName}</strong> },
              { key: 'course', header: t('courseLabel'), render: (s) => <Badge tone="primary">{s.courseCode}</Badge> },
              { key: 'ex', header: t('exerciseHeader'), render: (s) => s.exerciseTitle },
              { key: 'att', header: t('attemptHeader'), render: (s) => `#${s.attemptNumber}` },
              { key: 'status', header: t('statusLabel'), render: (s) => <StatusPill status={s.status} /> },
              {
                key: 'score',
                header: t('scoreHeader'),
                align: 'right',
                render: (s) => (s.latestScore !== null && s.latestScore !== undefined ? `${s.latestScore}%` : '—'),
              },
              { key: 'date', header: t('submittedHeader'), render: (s) => formatDate(s.submittedAtUtc) },
              {
                key: 'action',
                header: '',
                align: 'right',
                render: (s) => (
                  <Button size="sm" variant="secondary" onClick={() => setActiveId(s.id)}>
                    {t('inspectAndReview')}
                  </Button>
                ),
              },
            ]}
          />
        </Card>
      )}

      <Modal open={!!activeId} title={t('reviewSubmissionModal')} wide onClose={() => setActiveId(null)}>
        {detail ? (
          <div className="stack-md">
            <div className="row-between">
              <div>
                <strong>{detail.studentName}</strong> · {detail.exerciseTitle} ({detail.courseCode})
              </div>
              <div className="row-gap">
                <Badge>{detail.language}</Badge>
                <StatusPill status={detail.status} />
              </div>
            </div>

            {detail.sourceCode ? (
              <pre
                dir="ltr"
                className="mono"
                style={{
                  background: 'var(--background)',
                  border: '1px solid var(--border)',
                  borderRadius: 'var(--radius-md)',
                  padding: 14,
                  overflowX: 'auto',
                  fontSize: 12.5,
                  margin: 0,
                  textAlign: 'left',
                }}
              >
                {detail.sourceCode}
              </pre>
            ) : null}

            {detail.hasUploadedFile ? (
              <div>
                <Button size="sm" variant="secondary" onClick={() => downloadUploadedFile(detail)}>
                  <Download size={14} /> {t('downloadFileBtn', { name: detail.originalFileName ?? 'file' })}
                </Button>
              </div>
            ) : null}

            {detail.notes ? (
              <div style={{ fontSize: 13, color: 'var(--text-secondary)' }}>
                <strong>{t('studentNotesLabel')}</strong> {detail.notes}
              </div>
            ) : null}

            {detail.status === 'Submitted' ? (
              <div>
                <Button size="sm" variant="secondary" onClick={() => startReviewMutation.mutate(detail.id)}>
                  {t('markUnderReviewBtn')}
                </Button>
              </div>
            ) : null}

            {detail.status === 'Submitted' || detail.status === 'UnderReview' ? (
              <div className="stack-md" style={{ paddingTop: 12, borderTop: '1px solid var(--border)' }}>
                <div className="grid-2">
                  <Input label={t('scoreRangeLabel')} type="number" min={0} max={100} value={score} onChange={(e) => setScore(e.target.value)} />
                  <Select label={t('decisionLabel')} value={resultStatus} onChange={(e) => setResultStatus(e.target.value as ReviewResultStatus)}>
                    <option value="Accepted">{t('enumAccepted')}</option>
                    <option value="NeedsRevision">{t('enumNeedsRevision')}</option>
                    <option value="Rejected">{t('enumRejected')}</option>
                  </Select>
                </div>
                <Textarea label={t('commentsLabel')} value={comments} onChange={(e) => setComments(e.target.value)} />
                <Button onClick={handleSubmitReview} loading={submitReviewMutation.isPending}>
                  {t('submitReview')}
                </Button>
              </div>
            ) : null}

            {detail.reviews.length > 0 ? (
              <div className="stack-sm" style={{ paddingTop: 12, borderTop: '1px solid var(--border)' }}>
                <strong>{t('reviewHistoryTitle')}</strong>
                {detail.reviews.map((r) => (
                  <div key={r.id} style={{ padding: 10, border: '1px solid var(--border)', borderRadius: 'var(--radius-md)' }}>
                    <div className="row-between">
                      <span>{r.instructorName}</span>
                      <div className="row-gap">
                        <strong>{r.score}%</strong>
                        <StatusPill status={r.resultStatus} />
                      </div>
                    </div>
                    <p style={{ fontSize: 12.5, color: 'var(--text-secondary)', marginTop: 4 }}>{r.comments}</p>
                  </div>
                ))}
              </div>
            ) : null}
          </div>
        ) : (
          <Skeleton height={200} />
        )}
      </Modal>
    </div>
  );
}
