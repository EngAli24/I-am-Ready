import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Plus, X } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  DataTable,
  ErrorBanner,
  Input,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { MaterialDto, PagedResult, QuestionDto, TagDto } from '../../../types/api';

export default function AdminApprovalsPage() {
  const { t, translateEnum } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [newTag, setNewTag] = useState('');

  const { data: materials, isLoading: ml, error, refetch } = useQuery({
    queryKey: ['materials', 'admin-approvals'],
    queryFn: async () => (await apiClient.get<PagedResult<MaterialDto>>('/materials?pageSize=50')).data,
  });

  const { data: questions, isLoading: ql } = useQuery({
    queryKey: ['questions', 'admin-approvals'],
    queryFn: async () => (await apiClient.get<PagedResult<QuestionDto>>('/questions?pageSize=50')).data,
  });

  const { data: tags } = useQuery({
    queryKey: ['tags'],
    queryFn: async () => (await apiClient.get<TagDto[]>('/tags')).data,
  });

  const approveMatMutation = useMutation({
    mutationFn: async (id: string) => apiClient.patch(`/materials/${id}/approve`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['materials'] });
      pushToast(t('materialApprovedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const cancelMatMutation = useMutation({
    mutationFn: async (id: string) => apiClient.patch(`/materials/${id}/cancel`, { reason: 'Cancelled by admin' }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['materials'] });
      pushToast(t('materialCancelledToast'), 'info');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const approveQMutation = useMutation({
    mutationFn: async (id: string) => apiClient.patch(`/questions/${id}/approve`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['questions'] });
      pushToast(t('questionApprovedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const createTagMutation = useMutation({
    mutationFn: async () => apiClient.post('/tags', { name: newTag }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['tags'] });
      setNewTag('');
      pushToast(t('tagCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (ml || ql) return <Skeleton height={300} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('contentGovernanceEyebrow')}
          </span>
          <h1 className="page-title">{t('adminApprovalsTitle')}</h1>
          <p className="page-subtitle">{t('adminApprovalsSubtitle')}</p>
        </div>
      </div>

      <Card title={t('materialsReviewQueueTitle')}>
        <DataTable
          rowKey={(m) => m.id}
          data={materials?.items ?? []}
          columns={[
            { key: 'title', header: t('materialHeader'), render: (m) => <strong>{m.title}</strong> },
            { key: 'course', header: t('courseLabel'), render: (m) => <Badge tone="primary">{m.courseCode}</Badge> },
            { key: 'access', header: t('accessHeader'), render: (m) => <StatusPill status={m.accessLevel} /> },
            { key: 'status', header: t('statusLabel'), render: (m) => <StatusPill status={m.status} /> },
            {
              key: 'act',
              header: '',
              align: 'right',
              render: (m) =>
                m.status === 'Pending' ? (
                  <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
                    <Button size="sm" onClick={() => approveMatMutation.mutate(m.id)}>
                      <Check size={14} /> {t('approveBtn')}
                    </Button>
                    <Button size="sm" variant="danger" onClick={() => cancelMatMutation.mutate(m.id)}>
                      <X size={14} /> {t('cancel')}
                    </Button>
                  </div>
                ) : null,
            },
          ]}
        />
      </Card>

      <Card title={t('questionBankApprovalsTitle')}>
        <DataTable
          rowKey={(q) => q.id}
          data={questions?.items ?? []}
          columns={[
            { key: 'course', header: t('courseLabel'), render: (q) => <Badge tone="primary">{q.courseCode}</Badge> },
            { key: 'text', header: t('questionHeader'), render: (q) => <strong>{q.text}</strong> },
            { key: 'diff', header: t('difficultyHeader'), render: (q) => <Badge>{translateEnum(q.difficulty)}</Badge> },
            { key: 'status', header: t('statusLabel'), render: (q) => <StatusPill status={q.status} /> },
            {
              key: 'act',
              header: '',
              align: 'right',
              render: (q) =>
                q.status === 'Draft' ? (
                  <Button size="sm" onClick={() => approveQMutation.mutate(q.id)}>
                    <Check size={14} /> {t('approveBtn')}
                  </Button>
                ) : null,
            },
          ]}
        />
      </Card>

      <Card title={t('materialTagsTitle')}>
        <div className="row-gap" style={{ marginBottom: 14 }}>
          <Input placeholder={t('newTagPlaceholder')} value={newTag} onChange={(e) => setNewTag(e.target.value)} />
          <Button
            onClick={() => {
              if (!newTag.trim()) {
                pushToast(t('tagNameRequiredError'), 'error');
                return;
              }
              createTagMutation.mutate();
            }}
            loading={createTagMutation.isPending}
          >
            <Plus size={14} /> {t('addTagBtn')}
          </Button>
        </div>
        <div className="row-gap">
          {tags?.map((tg) => (
            <Badge key={tg.id} tone="primary">
              {tg.name} ({tg.materialCount})
            </Badge>
          ))}
        </div>
      </Card>
    </div>
  );
}
