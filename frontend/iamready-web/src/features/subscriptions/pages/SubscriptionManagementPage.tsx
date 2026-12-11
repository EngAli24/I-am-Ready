import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CreditCard, Receipt, Sparkles } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorBanner,
  Modal,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import type {
  PagedResult,
  PaymentDto,
  PaymentReceipt,
  PlanDto,
  SubscriptionCheckoutResponse,
  SubscriptionDto,
} from '../../../types/api';
import { useAuth } from '../../auth/AuthContext';
import { useI18n } from '../../../i18n/I18nContext';

export default function SubscriptionManagementPage() {
  const { refreshUser } = useAuth();
  const { t, translateEnum, formatDate, formatCurrency } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const [planModalOpen, setPlanModalOpen] = useState(false);
  const [checkoutData, setCheckoutData] = useState<SubscriptionCheckoutResponse | null>(null);
  const [receiptData, setReceiptData] = useState<PaymentReceipt | null>(null);
  const [cancelConfirmOpen, setCancelConfirmOpen] = useState(false);

  const createIdempotencyKey = () =>
    typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `${Date.now()}-${Math.random().toString(36).slice(2)}`;

  const { data: currentSub, isLoading: subLoading, error: subError, refetch } = useQuery({
    queryKey: ['subscriptions', 'current'],
    queryFn: async () => (await apiClient.get<SubscriptionDto | null>('/subscriptions/current')).data,
  });

  const { data: payments, isLoading: payLoading } = useQuery({
    queryKey: ['payments', 'my'],
    queryFn: async () => (await apiClient.get<PagedResult<PaymentDto>>('/payments/my?pageSize=20')).data,
  });

  const { data: plans } = useQuery({
    queryKey: ['plans', 'active'],
    queryFn: async () => (await apiClient.get<PlanDto[]>('/plans')).data,
  });

  const initiateUpgradeMutation = useMutation({
    mutationFn: async (planId: string) =>
      (
        await apiClient.post<SubscriptionCheckoutResponse>(
          '/subscriptions/upgrade',
          { planId, provider: 'SandboxSimulator' },
          { headers: { 'Idempotency-Key': createIdempotencyKey() } },
        )
      ).data,
    onSuccess: (res) => {
      setPlanModalOpen(false);
      if (res.checkoutAction.requiresExplicitConfirmation) {
        setCheckoutData(res);
      } else {
        qc.invalidateQueries({ queryKey: ['subscriptions'] });
        qc.invalidateQueries({ queryKey: ['payments'] });
        void refreshUser();
        pushToast(t('planActivatedToast', { name: res.subscription.planName }), 'success');
      }
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const initiateRenewMutation = useMutation({
    mutationFn: async () =>
      (
        await apiClient.post<SubscriptionCheckoutResponse>(
          '/subscriptions/renew',
          { provider: 'SandboxSimulator' },
          { headers: { 'Idempotency-Key': createIdempotencyKey() } },
        )
      ).data,
    onSuccess: (res) => {
      setPlanModalOpen(false);
      if (res.checkoutAction.requiresExplicitConfirmation) {
        setCheckoutData(res);
      } else {
        qc.invalidateQueries({ queryKey: ['subscriptions'] });
        qc.invalidateQueries({ queryKey: ['payments'] });
        void refreshUser();
        pushToast(t('planActivatedToast', { name: res.subscription.planName }), 'success');
      }
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const confirmSandboxMutation = useMutation({
    mutationFn: async ({ paymentId, outcome }: { paymentId: string; outcome: 'Paid' | 'Failed' | 'Cancelled' }) =>
      (await apiClient.post(`/payments/${paymentId}/sandbox-confirm`, { outcome })).data,
    onSuccess: async (_, vars) => {
      setCheckoutData(null);
      await qc.invalidateQueries({ queryKey: ['subscriptions'] });
      await qc.invalidateQueries({ queryKey: ['payments'] });
      await qc.invalidateQueries({ queryKey: ['notifications'] });
      await refreshUser();
      pushToast(
        vars.outcome === 'Paid'
          ? t('paymentConfirmedToast')
          : t('paymentMarkedToast', { outcome: translateEnum(vars.outcome) }),
        vars.outcome === 'Paid' ? 'success' : 'info',
      );
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const cancelSubMutation = useMutation({
    mutationFn: async () => (await apiClient.post<SubscriptionDto>('/subscriptions/cancel')).data,
    onSuccess: async () => {
      setCancelConfirmOpen(false);
      await qc.invalidateQueries({ queryKey: ['subscriptions'] });
      await refreshUser();
      pushToast(t('subCancelledToast'), 'info');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  async function openReceipt(paymentId: string) {
    try {
      const res = await apiClient.get<PaymentReceipt>(`/payments/${paymentId}/receipt`);
      setReceiptData(res.data);
    } catch (err) {
      pushToast(parseApiError(err), 'error');
    }
  }

  if (subLoading) return <Skeleton height={340} />;
  if (subError) return <ErrorBanner message={parseApiError(subError)} onRetry={() => refetch()} />;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('accountEyebrow')}
          </span>
          <h1 className="page-title">{t('subscriptionTitle')}</h1>
          <p className="page-subtitle">{t('subscriptionSubtitle')}</p>
        </div>
      </div>

      {/* Current Plan Card matching SRS Page 19 */}
      <Card>
        <div className="row-between">
          <div className="row-gap">
            <div
              style={{
                width: 40,
                height: 40,
                borderRadius: 'var(--radius-md)',
                background: 'var(--primary-muted)',
                border: '1px solid var(--primary-border)',
                display: 'grid',
                placeItems: 'center',
                color: 'var(--primary)',
              }}
            >
              <Sparkles size={18} />
            </div>
            <div>
              <div style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{t('currentPlan')}</div>
              <div className="row-gap" style={{ marginTop: 2 }}>
                <strong style={{ fontSize: 18 }}>{currentSub?.planName ?? t('enumFree')}</strong>
                <span style={{ color: 'var(--text-secondary)', fontSize: 13 }}>
                  {formatCurrency(currentSub?.planPriceInEgp ?? 0)}
                </span>
                {currentSub ? <StatusPill status={currentSub.status} /> : null}
                {currentSub?.cancelAtPeriodEnd ? <Badge tone="warning">{t('endsAtCycleClose')}</Badge> : null}
              </div>
              <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
                {currentSub
                  ? `${formatDate(currentSub.endDateUtc)} · ${
                      currentSub.isUnlimitedPractice
                        ? t('unlimitedDailyPractice')
                        : t('dailyPracticeQuota', { count: currentSub.dailyPracticeAttempts })
                    }`
                  : t('noActivePaidPlan')}
              </div>
            </div>
          </div>

          <div className="row-gap">
            {currentSub?.planTier === 'Premium' && currentSub.status === 'Active' ? (
              <Button variant="secondary" loading={initiateRenewMutation.isPending} onClick={() => initiateRenewMutation.mutate()}>
                {t('renewPlanBtn')}
              </Button>
            ) : null}
            <Button onClick={() => setPlanModalOpen(true)}>
              {currentSub?.planTier === 'Premium' ? t('changeRenewPlan') : t('upgradePlan')}
            </Button>
          </div>
        </div>
      </Card>

      {/* Payment History Card matching SRS Page 19 */}
      <Card title={t('paymentHistory')} subtitle={t('recentInvoices')}>
        {payLoading ? (
          <Skeleton height={120} />
        ) : !payments || payments.items.length === 0 ? (
          <EmptyState
            icon={CreditCard}
            title={t('noInvoicesTitle')}
            description={t('noInvoicesDesc')}
          />
        ) : (
          <div className="stack-sm">
            {payments.items.map((p) => (
              <div
                key={p.id}
                className="row-between"
                style={{
                  padding: '12px 14px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--border)',
                  background: 'var(--surface-secondary)',
                }}
              >
                <div className="row-gap">
                  <span style={{ fontSize: 13, fontWeight: 500, minWidth: 105 }}>
                    {formatDate(p.paidDateUtc ?? p.createdAtUtc)}
                  </span>
                  <span style={{ color: 'var(--text-secondary)', fontSize: 13 }}>
                    {p.planName} · {p.provider}
                  </span>
                  <StatusPill status={p.status} />
                </div>
                <div className="row-gap">
                  <span className="tabular-nums" style={{ fontWeight: 600 }}>
                    {formatCurrency(p.amount)}
                  </span>
                  {p.status === 'Paid' ? (
                    <Button variant="ghost" size="sm" onClick={() => openReceipt(p.id)} style={{ color: 'var(--primary)' }}>
                      <Receipt size={14} />
                      {t('receipt')}
                    </Button>
                  ) : p.status === 'Pending' ? (
                    <Button
                      variant="secondary"
                      size="sm"
                      onClick={() =>
                        setCheckoutData({
                          subscription: currentSub ?? {
                            id: p.subscriptionId,
                            studentId: p.studentId,
                            studentName: '',
                            planId: '',
                            planName: p.planName,
                            planTier: 'Premium',
                            planPriceInEgp: p.amount,
                            dailyPracticeAttempts: 0,
                            isUnlimitedPractice: true,
                            status: 'PendingPayment',
                            startDateUtc: p.createdAtUtc,
                            endDateUtc: p.createdAtUtc,
                            cancelAtPeriodEnd: false,
                            createdAtUtc: p.createdAtUtc,
                          },
                          payment: { ...p, studentName: currentSub?.studentName ?? '' },
                          checkoutAction: {
                            mode: 'SandboxSimulator',
                            provider: p.provider,
                            instructions: t('sandboxNotice'),
                            requiresExplicitConfirmation: true,
                          },
                        })
                      }
                    >
                      {t('resumeCheckoutBtn')}
                    </Button>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* Cancel Subscription Card matching SRS Page 19 */}
      <Card>
        <div className="row-between">
          <div>
            <div style={{ fontWeight: 600, fontSize: 14 }}>{t('cancelSubscription')}</div>
            <p style={{ fontSize: 12.5, color: 'var(--text-secondary)', marginTop: 3 }}>
              {t('cancelSubDesc')}
            </p>
          </div>
          <Button
            variant="danger"
            disabled={!currentSub || currentSub.cancelAtPeriodEnd}
            onClick={() => setCancelConfirmOpen(true)}
          >
            {t('cancelPlan')}
          </Button>
        </div>
      </Card>

      {/* Plan Selection Modal */}
      <Modal open={planModalOpen} title={t('choosePlanTitle')} onClose={() => setPlanModalOpen(false)}>
        <div className="stack-md">
          {plans?.map((plan) => (
            <div
              key={plan.id}
              style={{
                padding: 16,
                borderRadius: 'var(--radius-md)',
                border: '1px solid var(--border-strong)',
                background: 'var(--surface-secondary)',
              }}
            >
              <div className="row-between">
                <div>
                  <div className="row-gap">
                    <strong style={{ fontSize: 16 }}>{plan.name}</strong>
                    <Badge tone={plan.tier === 'Premium' ? 'primary' : 'neutral'}>{translateEnum(plan.tier)}</Badge>
                  </div>
                  <p style={{ fontSize: 12.5, color: 'var(--text-secondary)', marginTop: 4 }}>{plan.description}</p>
                  <p style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
                    {plan.isUnlimitedPractice
                      ? t('unlimitedPracticePlusPremium')
                      : t('dailyPracticeQuota', { count: plan.dailyPracticeAttempts })}
                  </p>
                </div>
                <div style={{ textAlign: 'end' }}>
                  <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 700 }}>
                    {formatCurrency(plan.priceInEgp)}
                  </div>
                  <Button
                    size="sm"
                    style={{ marginTop: 8 }}
                    disabled={currentSub?.planId === plan.id && currentSub?.planTier === 'Free' && currentSub?.status === 'Active'}
                    loading={initiateUpgradeMutation.isPending || initiateRenewMutation.isPending}
                    onClick={() => {
                      if (currentSub?.planId === plan.id && currentSub?.planTier === 'Premium' && currentSub?.status === 'Active') {
                        initiateRenewMutation.mutate();
                      } else {
                        initiateUpgradeMutation.mutate(plan.id);
                      }
                    }}
                  >
                    {currentSub?.planId === plan.id && currentSub?.planTier === 'Premium' && currentSub?.status === 'Active'
                      ? t('renewPlanBtn')
                      : currentSub?.planId === plan.id && currentSub?.status === 'Active'
                        ? t('planActiveLabel')
                        : t('selectPlanBtn', { name: plan.name })}
                  </Button>
                </div>
              </div>
            </div>
          ))}
        </div>
      </Modal>

      {/* Sandbox Checkout Simulator Modal */}
      <Modal
        open={!!checkoutData}
        title={t('sandboxSimulatorTitle')}
        onClose={() => setCheckoutData(null)}
      >
        {checkoutData ? (
          <div className="stack-md">
            <div
              style={{
                padding: 14,
                borderRadius: 'var(--radius-md)',
                background: 'var(--warning-muted)',
                border: '1px solid rgba(245, 183, 73, 0.35)',
                fontSize: 13,
              }}
            >
              {t('sandboxNotice')}
            </div>

            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('planLabel')}</span>
              <strong>{checkoutData.subscription.planName}</strong>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('amountDueLabel')}</span>
              <strong className="tabular-nums">{formatCurrency(checkoutData.payment.amount)}</strong>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('transactionRefLabel')}</span>
              <span className="mono">{checkoutData.payment.providerTransactionRef}</span>
            </div>

            <div className="row-gap" style={{ justifyContent: 'flex-end', marginTop: 8 }}>
              <Button
                variant="danger"
                loading={confirmSandboxMutation.isPending}
                onClick={() =>
                  confirmSandboxMutation.mutate({ paymentId: checkoutData.payment.id, outcome: 'Failed' })
                }
              >
                {t('simulateFailure')}
              </Button>
              <Button
                variant="secondary"
                loading={confirmSandboxMutation.isPending}
                onClick={() =>
                  confirmSandboxMutation.mutate({ paymentId: checkoutData.payment.id, outcome: 'Cancelled' })
                }
              >
                {t('cancel')}
              </Button>
              <Button
                loading={confirmSandboxMutation.isPending}
                onClick={() =>
                  confirmSandboxMutation.mutate({ paymentId: checkoutData.payment.id, outcome: 'Paid' })
                }
              >
                {t('confirmPaid')}
              </Button>
            </div>
          </div>
        ) : null}
      </Modal>

      {/* Receipt Modal */}
      <Modal open={!!receiptData} title={t('paymentReceiptTitle')} onClose={() => setReceiptData(null)}>
        {receiptData ? (
          <div className="stack-sm">
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('receiptNumberLabel')}</span>
              <strong className="mono">{receiptData.receiptNumber}</strong>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('studentLabel')}</span>
              <span>{receiptData.studentName} ({receiptData.studentEmail})</span>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('planLabel')}</span>
              <span>{receiptData.planName}</span>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('providerLabel')}</span>
              <span>{receiptData.provider}</span>
            </div>
            <div className="row-between">
              <span style={{ color: 'var(--text-secondary)' }}>{t('paidDateLabel')}</span>
              <span>{formatDate(receiptData.paidDateUtc)}</span>
            </div>
            <div className="row-between" style={{ paddingTop: 10, borderTop: '1px solid var(--border)' }}>
              <strong>{t('totalPaidLabel')}</strong>
              <strong className="tabular-nums" style={{ color: 'var(--success)', fontSize: 16 }}>
                {formatCurrency(receiptData.amount)}
              </strong>
            </div>
          </div>
        ) : null}
      </Modal>

      <ConfirmDialog
        open={cancelConfirmOpen}
        title={t('cancelConfirmTitle')}
        message={t('cancelConfirmMessage')}
        confirmLabel={t('cancelConfirmBtn')}
        danger
        loading={cancelSubMutation.isPending}
        onConfirm={() => cancelSubMutation.mutate()}
        onCancel={() => setCancelConfirmOpen(false)}
      />
    </div>
  );
}
