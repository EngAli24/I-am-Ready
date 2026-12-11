import { useQuery } from '@tanstack/react-query';
import { CreditCard, Users } from 'lucide-react';
import { useState } from 'react';
import {
  Button,
  Card,
  DataTable,
  ErrorBanner,
  Input,
  Select,
  Skeleton,
  StatusPill,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { PagedResult, TrackSummary } from '../../../types/api';

interface AdminReportDto {
  totalStudents: number;
  activeStudents: number;
  courseEnrollments: {
    courseId: string;
    courseCode: string;
    courseTitle: string;
    activeEnrollments: number;
  }[];
  quizPerformance: {
    quizId: string;
    quizTitle: string;
    attemptCount: number;
    averageScore: number;
  }[];
  submissionStats: { status: string; count: number }[];
  subscriptionStats: { status: string; count: number }[];
  paymentStats: { status: string; count: number }[];
  totalPaidRevenueEgp: number;
}

export default function AdminReportsPage() {
  const { t, formatCurrency } = useI18n();
  const [trackId, setTrackId] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');

  const tracksQuery = useQuery({
    queryKey: ['tracks', 'all'],
    queryFn: async () => (await apiClient.get<PagedResult<TrackSummary>>('/tracks?pageSize=50')).data,
  });

  const reportQuery = useQuery({
    queryKey: ['reports', 'admin', trackId, fromDate, toDate],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (trackId) params.set('trackId', trackId);
      if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
      if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
      const qs = params.toString();
      return (await apiClient.get<AdminReportDto>(`/reports/admin/overview${qs ? `?${qs}` : ''}`)).data;
    },
  });

  if (reportQuery.isLoading) return <Skeleton height={340} />;
  if (reportQuery.error || !reportQuery.data) {
    return <ErrorBanner message={parseApiError(reportQuery.error)} onRetry={() => reportQuery.refetch()} />;
  }

  const data = reportQuery.data;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navReports')}
          </span>
          <h1 className="page-title">{t('adminReportsTitle')}</h1>
          <p className="page-subtitle">{t('adminReportsSubtitle')}</p>
        </div>
      </div>

      <Card title={t('reportFiltersTitle')}>
        <div className="grid-4" style={{ alignItems: 'end' }}>
          <Select label={t('filterByTrackLabel')} value={trackId} onChange={(e) => setTrackId(e.target.value)}>
            <option value="">{t('allTracks')}</option>
            {(tracksQuery.data?.items ?? []).map((tr) => (
              <option key={tr.id} value={tr.id}>
                {tr.name}
              </option>
            ))}
          </Select>

          <Input label={t('fromDateLabel')} type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
          <Input label={t('toDateLabel')} type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />

          <Button
            variant="secondary"
            onClick={() => {
              setTrackId('');
              setFromDate('');
              setToDate('');
            }}
          >
            {t('resetFiltersBtn')}
          </Button>
        </div>
      </Card>

      <div className="grid-3">
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('totalStudents')}</span>
            <Users size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.totalStudents}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('activeStudentsLabel')}</span>
            <StatusPill status="Active" />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {data.activeStudents}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('paidRevenueFilteredLabel')}</span>
            <CreditCard size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8, color: 'var(--success)' }}>
            {formatCurrency(data.totalPaidRevenueEgp)}
          </div>
        </Card>
      </div>

      <div className="grid-2">
        <Card title={t('courseEnrollmentsTitle')}>
          <DataTable
            rowKey={(c) => c.courseId}
            data={data.courseEnrollments}
            columns={[
              { key: 'code', header: t('codeLabel'), render: (c) => <span className="mono">{c.courseCode}</span> },
              { key: 'title', header: t('courseLabel'), render: (c) => <strong>{c.courseTitle}</strong> },
              { key: 'cnt', header: t('activeEnrollmentsHeader'), align: 'right', render: (c) => c.activeEnrollments },
            ]}
          />
        </Card>

        <Card title={t('quizPerformanceTitle')}>
          <DataTable
            rowKey={(q) => q.quizId}
            data={data.quizPerformance}
            columns={[
              { key: 'title', header: t('quizHeader'), render: (q) => <strong>{q.quizTitle}</strong> },
              { key: 'cnt', header: t('attemptsHeader'), align: 'right', render: (q) => q.attemptCount },
              { key: 'avg', header: t('averageScoreHeader'), align: 'right', render: (q) => `${q.averageScore}%` },
            ]}
          />
        </Card>
      </div>

      <div className="grid-3">
        <Card title={t('submissionBreakdownTitle')}>
          <DataTable
            rowKey={(s) => s.status}
            data={data.submissionStats}
            columns={[
              { key: 'status', header: t('statusLabel'), render: (s) => <StatusPill status={s.status} /> },
              { key: 'count', header: t('countLabel'), align: 'right', render: (s) => s.count },
            ]}
          />
        </Card>

        <Card title={t('subscriptionBreakdownTitle')}>
          <DataTable
            rowKey={(s) => s.status}
            data={data.subscriptionStats}
            columns={[
              { key: 'status', header: t('statusLabel'), render: (s) => <StatusPill status={s.status} /> },
              { key: 'count', header: t('countLabel'), align: 'right', render: (s) => s.count },
            ]}
          />
        </Card>

        <Card title={t('paymentBreakdownTitle')}>
          <DataTable
            rowKey={(p) => p.status}
            data={data.paymentStats}
            columns={[
              { key: 'status', header: t('statusLabel'), render: (p) => <StatusPill status={p.status} /> },
              { key: 'count', header: t('countLabel'), align: 'right', render: (p) => p.count },
            ]}
          />
        </Card>
      </div>
    </div>
  );
}
