import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  DataTable,
  ErrorBanner,
  Input,
  Modal,
  Select,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { PagedResult, PaymentDto, PlanDto, PlanTier, SubscriptionDto } from '../../../types/api';

export default function AdminCommercialPage() {
  const { t, translateEnum, formatDate, formatCurrency } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [planModal, setPlanModal] = useState(false);
  const [name, setName] = useState('');
  const [tier, setTier] = useState<PlanTier>('Premium');
  const [price, setPrice] = useState('250');
  const [dailyAttempts, setDailyAttempts] = useState('0');
  const [unlimited, setUnlimited] = useState(true);
  const [durationDays, setDurationDays] = useState('30');

  const { data: plans, isLoading, error, refetch } = useQuery({
    queryKey: ['admin', 'plans'],
    queryFn: async () => (await apiClient.get<PlanDto[]>('/plans?includeInactive=true')).data,
  });

  const { data: subscriptions } = useQuery({
    queryKey: ['admin', 'subscriptions'],
    queryFn: async () => (await apiClient.get<PagedResult<SubscriptionDto>>('/subscriptions?pageSize=30')).data,
  });

  const { data: payments } = useQuery({
    queryKey: ['admin', 'payments'],
    queryFn: async () => (await apiClient.get<PagedResult<PaymentDto>>('/payments?pageSize=30')).data,
  });

  const [refundTarget, setRefundTarget] = useState<PaymentDto | null>(null);
  const [refundReason, setRefundReason] = useState(t('refundDefaultReason'));

  const handleCreatePlan = () => {
    const p = Number(price);
    const da = Number(dailyAttempts);
    const dd = Number(durationDays);
    if (!name.trim() || !Number.isFinite(p) || p < 0 || !Number.isInteger(da) || da < 0 || !Number.isInteger(dd) || dd < 1) {
      pushToast(t('planInvalidFieldsError'), 'error');
      return;
    }
    createPlanMutation.mutate();
  };

  const createPlanMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/plans', {
        name: name.trim(),
        description: `${name.trim()} membership plan`,
        tier,
        priceInEgp: Number(price),
        dailyPracticeAttempts: Number(dailyAttempts),
        isUnlimitedPractice: unlimited,
        durationDays: Number(durationDays),
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
      setPlanModal(false);
      setName('');
      pushToast(t('planCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const togglePlanMutation = useMutation({
    mutationFn: async ({ id, active }: { id: string; active: boolean }) =>
      apiClient.patch(`/plans/${id}/${active ? 'deactivate' : 'activate'}`),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'plans'] });
      pushToast(t('planStatusUpdatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const refundMutation = useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason: string }) =>
      apiClient.post(`/payments/${id}/refund`, { reason }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'payments'] });
      qc.invalidateQueries({ queryKey: ['admin', 'subscriptions'] });
      setRefundTarget(null);
      pushToast(t('paymentRefundedToast'), 'info');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  if (isLoading) return <Skeleton height={320} />;
  if (error) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navCommercialAds')}
          </span>
          <h1 className="page-title">{t('adminCommercialTitle')}</h1>
          <p className="page-subtitle">{t('adminCommercialSubtitle')}</p>
        </div>
        <Button onClick={() => setPlanModal(true)}>
          <Plus size={14} /> {t('createPlanBtn')}
        </Button>
      </div>

      <Card title={t('plansTitle')}>
        <DataTable
          rowKey={(p) => p.id}
          data={plans ?? []}
          columns={[
            { key: 'name', header: t('planLabel'), render: (p) => <strong>{p.name}</strong> },
            { key: 'tier', header: t('tierHeader'), render: (p) => <Badge tone={p.tier === 'Premium' ? 'primary' : 'neutral'}>{translateEnum(p.tier)}</Badge> },
            { key: 'price', header: t('priceHeader'), align: 'right', render: (p) => formatCurrency(p.priceInEgp) },
            {
              key: 'cap',
              header: t('dailyPracticeHeader'),
              render: (p) => (p.isUnlimitedPractice ? t('unlimitedLabel') : t('perDayQuota', { count: p.dailyPracticeAttempts })),
            },
            { key: 'status', header: t('statusLabel'), render: (p) => <StatusPill status={p.isActive ? 'Active' : 'Inactive'} /> },
            {
              key: 'act',
              header: '',
              align: 'right',
              render: (p) => (
                <Button size="sm" variant="secondary" onClick={() => togglePlanMutation.mutate({ id: p.id, active: p.isActive })}>
                  {p.isActive ? t('deactivateBtn') : t('activateBtn')}
                </Button>
              ),
            },
          ]}
        />
      </Card>

      <Card title={t('subscriptionsTitle')}>
        <DataTable
          rowKey={(s) => s.id}
          data={subscriptions?.items ?? []}
          columns={[
            { key: 'stu', header: t('studentLabel'), render: (s) => <strong>{s.studentName}</strong> },
            { key: 'plan', header: t('planLabel'), render: (s) => s.planName },
            { key: 'status', header: t('statusLabel'), render: (s) => <StatusPill status={s.status} /> },
            { key: 'end', header: t('expiresHeader'), render: (s) => formatDate(s.endDateUtc) },
          ]}
        />
      </Card>

      <Card title={t('paymentsTitle')}>
        <DataTable
          rowKey={(p) => p.id}
          data={payments?.items ?? []}
          columns={[
            { key: 'plan', header: t('planLabel'), render: (p) => <strong>{p.planName}</strong> },
            { key: 'prov', header: t('providerLabel'), render: (p) => p.provider },
            { key: 'amt', header: t('amountHeader'), align: 'right', render: (p) => formatCurrency(p.amount) },
            { key: 'status', header: t('statusLabel'), render: (p) => <StatusPill status={p.status} /> },
            { key: 'rcp', header: t('receipt'), render: (p) => <span className="mono">{p.receiptNumber ?? '—'}</span> },
            {
              key: 'act',
              header: '',
              align: 'right',
              render: (p) =>
                p.status === 'Paid' ? (
                  <Button
                    size="sm"
                    variant="danger"
                    onClick={() => {
                      setRefundReason(t('refundDefaultReason'));
                      setRefundTarget(p);
                    }}
                  >
                    {t('refundBtn')}
                  </Button>
                ) : null,
            },
          ]}
        />
      </Card>

      <Modal open={planModal} title={t('createPlanModal')} onClose={() => setPlanModal(false)}>
        <div className="stack-md">
          <Input label={t('planNameLabel')} value={name} onChange={(e) => setName(e.target.value)} />
          <div className="grid-2">
            <Select label={t('tierHeader')} value={tier} onChange={(e) => setTier(e.target.value as PlanTier)}>
              <option value="Free">{t('enumFree')}</option>
              <option value="Premium">{t('enumPremium')}</option>
            </Select>
            <Input label={t('priceEgpLabel')} type="number" step="0.01" value={price} onChange={(e) => setPrice(e.target.value)} />
          </div>
          <div className="grid-2">
            <Input label={t('dailyAttemptsInputLabel')} type="number" value={dailyAttempts} onChange={(e) => setDailyAttempts(e.target.value)} />
            <Input label={t('durationDaysLabel')} type="number" value={durationDays} onChange={(e) => setDurationDays(e.target.value)} />
          </div>
          <label className="row-gap">
            <input type="checkbox" checked={unlimited} onChange={(e) => setUnlimited(e.target.checked)} />
            <span>{t('unlimitedPracticeCheckbox')}</span>
          </label>
          <Button onClick={handleCreatePlan} loading={createPlanMutation.isPending}>
            {t('savePlanBtn')}
          </Button>
        </div>
      </Modal>

      <Modal open={!!refundTarget} title={t('refundModalTitle')} onClose={() => setRefundTarget(null)}>
        <div className="stack-md">
          <p style={{ fontSize: 13.5, color: 'var(--text-secondary)' }}>
            {refundTarget ? `${refundTarget.planName} · ${formatCurrency(refundTarget.amount)}` : ''}
          </p>
          <Input label={t('refundReasonLabel')} value={refundReason} onChange={(e) => setRefundReason(e.target.value)} />
          <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
            <Button variant="secondary" onClick={() => setRefundTarget(null)}>
              {t('cancel')}
            </Button>
            <Button
              variant="danger"
              loading={refundMutation.isPending}
              onClick={() => {
                if (!refundTarget) return;
                if (!refundReason.trim()) {
                  pushToast(t('refundReasonRequired'), 'error');
                  return;
                }
                refundMutation.mutate({ id: refundTarget.id, reason: refundReason.trim() });
              }}
            >
              {t('refundConfirmBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
