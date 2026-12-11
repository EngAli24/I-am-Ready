import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, XCircle } from 'lucide-react';
import { Link, useParams } from 'react-router-dom';
import { Badge, Button, Card, ErrorBanner, Skeleton, StatusPill } from '../../../components/ui/UiPrimitives';
import { useI18n } from '../../../i18n/I18nContext';
import { apiClient, parseApiError } from '../../../services/apiClient';
import type { QuizAttemptResult } from '../../../types/api';

export default function QuizResultPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const { t, formatDate } = useI18n();

  const { data: result, isLoading, error, refetch } = useQuery({
    queryKey: ['quiz-attempts', attemptId],
    queryFn: async () => (await apiClient.get<QuizAttemptResult>(`/quiz-attempts/${attemptId}`)).data,
    enabled: !!attemptId,
  });

  if (isLoading) return <Skeleton height={300} />;
  if (error || !result) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('attemptSummaryEyebrow')}
          </span>
          <h1 className="page-title">{result.quizTitle}</h1>
          <div className="row-gap" style={{ marginTop: 4 }}>
            <p className="page-subtitle" style={{ margin: 0 }}>{t('submittedAtLabel', { date: formatDate(result.submitTimeUtc ?? result.startTimeUtc) })}</p>
            <Badge>{t('quizVersionBadge', { v: result.quizVersion ?? 1 })}</Badge>
          </div>
        </div>
        <Link to="/app/student/quizzes">
          <Button variant="secondary">{t('backToQuizzes')}</Button>
        </Link>
      </div>

      <div className="grid-3">
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('finalScore')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 6, color: 'var(--primary)' }}>
            {result.score ?? 0}%
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('statusLabel')}</div>
          <div style={{ marginTop: 10 }}>
            <StatusPill status={result.status} />
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('correctAnswersLabel')}</div>
          <div className="tabular-nums" style={{ fontSize: 30, fontWeight: 700, marginTop: 6 }}>
            {result.questionResults.filter((q) => q.isCorrect).length} / {result.questionResults.length}
          </div>
        </Card>
      </div>

      <div className="stack-md">
        {result.questionResults.map((qr, idx) => (
          <Card key={qr.questionId}>
            <div className="row-between" style={{ marginBottom: 8 }}>
              <span className="row-gap" style={{ fontWeight: 600 }}>
                {qr.isCorrect ? (
                  <CheckCircle2 size={17} color="var(--success)" />
                ) : (
                  <XCircle size={17} color="var(--danger)" />
                )}
                {idx + 1}. {qr.questionText}
              </span>
              <Badge tone={qr.isCorrect ? 'success' : 'danger'}>
                {qr.isCorrect ? t('correctLabel') : t('incorrectLabel')}
              </Badge>
            </div>
            {qr.choices && qr.choices.length > 0 ? (
              <div className="stack-sm" style={{ marginTop: 8 }}>
                {qr.choices.map((c) => (
                  <div
                    key={c.choiceId}
                    className="row-between"
                    style={{
                      padding: '8px 12px',
                      borderRadius: 'var(--radius-sm)',
                      border: `1px solid ${c.isCorrect ? 'var(--success)' : c.isSelected ? 'var(--danger)' : 'var(--border)'}`,
                      background: c.isCorrect
                        ? 'var(--success-bg, var(--surface-secondary))'
                        : c.isSelected
                          ? 'var(--danger-bg, var(--surface-secondary))'
                          : 'var(--surface-secondary)',
                      fontSize: 13.5,
                    }}
                  >
                    <span>{c.text}</span>
                    <div className="row-gap">
                      {c.isSelected ? <Badge tone={c.isCorrect ? 'success' : 'danger'}>{t('yourChoiceLabel')}</Badge> : null}
                      {c.isCorrect ? <Badge tone="success">{t('correctChoiceLabel')}</Badge> : null}
                    </div>
                  </div>
                ))}
              </div>
            ) : null}
            {qr.explanation ? (
              <p style={{ fontSize: 13, color: 'var(--text-secondary)', marginTop: 6 }}>
                <strong>{t('explanationLabel')}</strong> {qr.explanation}
              </p>
            ) : null}
          </Card>
        ))}
      </div>
    </div>
  );
}
