import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BarChart2, Megaphone, MousePointerClick, Pencil, Plus, Trash2 } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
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
import { isSafeHttpUrl } from '../../../utils/formatters';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import type { AdCampaignDto, AdCampaignStatus, PagedResult, TrackSummary } from '../../../types/api';

interface AdEventDto {
  id: string;
  adCampaignId: string;
  userId: string;
  userEmail: string;
  eventType: 'Impression' | 'Click';
  occurredAtUtc: string;
}

interface CampaignFormState {
  trackId: string;
  title: string;
  description: string;
  targetUrl: string;
  status: AdCampaignStatus;
  startDate: string;
  endDate: string;
}

function toInputDate(iso?: string): string {
  if (!iso) return new Date().toISOString().slice(0, 10);
  return iso.slice(0, 10);
}

export default function AdminCampaignsPage() {
  const { pushToast } = useToast();
  const { t, translateEnum, formatDate } = useI18n();
  const qc = useQueryClient();

  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<AdCampaignDto | null>(null);
  const [eventsCampaign, setEventsCampaign] = useState<AdCampaignDto | null>(null);
  const [form, setForm] = useState<CampaignFormState>(() => ({
    trackId: '',
    title: '',
    description: '',
    targetUrl: '',
    status: 'Active',
    startDate: new Date().toISOString().slice(0, 10),
    endDate: new Date(Date.now() + 30 * 86400_000).toISOString().slice(0, 10),
  }));

  const campaignsQuery = useQuery({
    queryKey: ['admin', 'campaigns'],
    queryFn: async () => (await apiClient.get<PagedResult<AdCampaignDto>>('/advertisements/campaigns?pageSize=50')).data,
  });

  const tracksQuery = useQuery({
    queryKey: ['tracks', 'all'],
    queryFn: async () => (await apiClient.get<PagedResult<TrackSummary>>('/tracks?pageSize=50')).data,
  });

  const eventsQuery = useQuery({
    queryKey: ['admin', 'campaign-events', eventsCampaign?.id],
    enabled: Boolean(eventsCampaign),
    queryFn: async () =>
      (await apiClient.get<PagedResult<AdEventDto>>(`/advertisements/campaigns/${eventsCampaign!.id}/events?pageSize=25`)).data,
  });

  const saveMutation = useMutation({
    mutationFn: async () => {
      const payload = {
        trackId: form.trackId,
        title: form.title.trim(),
        description: form.description.trim(),
        targetUrl: form.targetUrl.trim() || null,
        status: form.status,
        startDateUtc: new Date(`${form.startDate}T00:00:00Z`).toISOString(),
        endDateUtc: new Date(`${form.endDate}T23:59:59Z`).toISOString(),
      };
      if (editingId) {
        return apiClient.put(`/advertisements/campaigns/${editingId}`, payload);
      }
      return apiClient.post('/advertisements/campaigns', payload);
    },
    onSuccess: () => {
      pushToast(editingId ? t('campaignUpdatedToast') : t('campaignCreatedToast'), 'success');
      setModalOpen(false);
      setEditingId(null);
      qc.invalidateQueries({ queryKey: ['admin', 'campaigns'] });
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => apiClient.delete(`/advertisements/campaigns/${id}`),
    onSuccess: () => {
      pushToast(t('campaignDeletedToast'), 'info');
      setDeleteTarget(null);
      qc.invalidateQueries({ queryKey: ['admin', 'campaigns'] });
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const openCreate = () => {
    setEditingId(null);
    setForm({
      trackId: tracksQuery.data?.items[0]?.id ?? '',
      title: '',
      description: '',
      targetUrl: '',
      status: 'Active',
      startDate: new Date().toISOString().slice(0, 10),
      endDate: new Date(Date.now() + 30 * 86400_000).toISOString().slice(0, 10),
    });
    setModalOpen(true);
  };

  const openEdit = (c: AdCampaignDto) => {
    setEditingId(c.id);
    setForm({
      trackId: c.trackId,
      title: c.title,
      description: c.description,
      targetUrl: c.targetUrl ?? '',
      status: c.status,
      startDate: toInputDate(c.startDateUtc),
      endDate: toInputDate(c.endDateUtc),
    });
    setModalOpen(true);
  };

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!form.trackId) {
      pushToast(t('selectTargetTrackError'), 'error');
      return;
    }
    if (!form.title.trim() || !form.description.trim()) {
      pushToast(t('campaignTitleRequiredError'), 'error');
      return;
    }
    if (form.targetUrl.trim() && !isSafeHttpUrl(form.targetUrl.trim())) {
      pushToast(t('unsafeExternalUrl'), 'error');
      return;
    }
    if (!form.startDate || !form.endDate || form.endDate < form.startDate) {
      pushToast(t('campaignDatesInvalidError'), 'error');
      return;
    }
    saveMutation.mutate();
  };

  if (campaignsQuery.isLoading || tracksQuery.isLoading) return <Skeleton height={320} />;
  if (campaignsQuery.error) return <ErrorBanner message={parseApiError(campaignsQuery.error)} onRetry={() => campaignsQuery.refetch()} />;

  const items = campaignsQuery.data?.items ?? [];
  const totalImpressions = items.reduce((acc, c) => acc + c.impressionCount, 0);
  const totalClicks = items.reduce((acc, c) => acc + c.clickCount, 0);
  const activeCount = items.filter((c) => c.status === 'Active').length;

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navCommercialAds')}
          </span>
          <h1 className="page-title">{t('adminCampaignsTitle')}</h1>
          <p className="page-subtitle">{t('adminCampaignsSubtitle')}</p>
        </div>
        <Button onClick={openCreate}>
          <Plus size={15} /> {t('newCampaignBtn')}
        </Button>
      </div>

      <div className="grid-4">
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('totalCampaigns')}</span>
            <Megaphone size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {items.length}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('activeCampaigns')}</span>
            <StatusPill status="Active" />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {activeCount}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('totalImpressions')}</span>
            <BarChart2 size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {totalImpressions}
          </div>
        </Card>
        <Card>
          <div className="row-between" style={{ color: 'var(--text-secondary)', fontSize: 12.5 }}>
            <span>{t('totalClicks')}</span>
            <MousePointerClick size={15} />
          </div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 8 }}>
            {totalClicks}
          </div>
        </Card>
      </div>

      <Card title={t('campaignsTitle')}>
        {items.length === 0 ? (
          <EmptyState
            icon={Megaphone}
            title={t('noCampaignsTitle')}
            description={t('noCampaignsDesc')}
            action={<Button onClick={openCreate}>{t('createFirstCampaignBtn')}</Button>}
          />
        ) : (
          <DataTable
            rowKey={(c) => c.id}
            data={items}
            columns={[
              {
                key: 'title',
                header: t('campaignHeader'),
                render: (c) => (
                  <div>
                    <strong>{c.title}</strong>
                    <div style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{c.description}</div>
                  </div>
                ),
              },
              { key: 'track', header: t('targetTrackHeader'), render: (c) => c.trackName },
              { key: 'status', header: t('statusLabel'), render: (c) => <StatusPill status={c.status} /> },
              {
                key: 'window',
                header: t('scheduleHeader'),
                render: (c) => `${formatDate(c.startDateUtc)} — ${formatDate(c.endDateUtc)}`,
              },
              {
                key: 'metrics',
                header: t('impressionsClicksHeader'),
                align: 'right',
                render: (c) => (
                  <span className="tabular-nums">
                    {c.impressionCount} / {c.clickCount}
                  </span>
                ),
              },
              {
                key: 'actions',
                header: t('actionsLabel'),
                align: 'right',
                render: (c) => (
                  <div className="row-gap" style={{ justifyContent: 'flex-end' }}>
                    <Button variant="ghost" size="sm" onClick={() => setEventsCampaign(c)} title={t('eventsBtn')}>
                      <BarChart2 size={14} /> {t('eventsBtn')}
                    </Button>
                    <Button variant="secondary" size="sm" onClick={() => openEdit(c)}>
                      <Pencil size={14} /> {t('edit')}
                    </Button>
                    <Button variant="danger" size="sm" onClick={() => setDeleteTarget(c)}>
                      <Trash2 size={14} /> {t('delete')}
                    </Button>
                  </div>
                ),
              },
            ]}
          />
        )}
      </Card>

      <Modal open={modalOpen} title={editingId ? t('editCampaignModal') : t('createCampaignModal')} onClose={() => setModalOpen(false)}>
        <form onSubmit={handleSubmit} className="stack-md">
          <Select
            label={t('targetTrackHeader')}
            value={form.trackId}
            onChange={(e) => setForm((f) => ({ ...f, trackId: e.target.value }))}
            required
          >
            <option value="">{t('selectTrackOption')}</option>
            {(tracksQuery.data?.items ?? []).map((tr) => (
              <option key={tr.id} value={tr.id}>
                {tr.name}
              </option>
            ))}
          </Select>

          <Input
            label={t('campaignTitleLabel')}
            value={form.title}
            onChange={(e) => setForm((f) => ({ ...f, title: e.target.value }))}
            required
          />

          <Textarea
            label={t('descriptionLabel')}
            rows={3}
            value={form.description}
            onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
            required
          />

          <Input
            label={t('targetUrlOptionalLabel')}
            value={form.targetUrl}
            onChange={(e) => setForm((f) => ({ ...f, targetUrl: e.target.value }))}
            placeholder="https://iamready.local/events/hackathon"
          />

          <div className="grid-3">
            <Select
              label={t('statusLabel')}
              value={form.status}
              onChange={(e) => setForm((f) => ({ ...f, status: e.target.value as AdCampaignStatus }))}
            >
              <option value="Draft">{t('enumDraft')}</option>
              <option value="Active">{t('enumActive')}</option>
              <option value="Paused">{t('enumPaused')}</option>
              <option value="Ended">{t('enumEnded')}</option>
            </Select>

            <Input
              label={t('startDateLabel')}
              type="date"
              value={form.startDate}
              onChange={(e) => setForm((f) => ({ ...f, startDate: e.target.value }))}
              required
            />

            <Input
              label={t('endDateLabel')}
              type="date"
              value={form.endDate}
              onChange={(e) => setForm((f) => ({ ...f, endDate: e.target.value }))}
              required
            />
          </div>

          <div className="row-gap" style={{ justifyContent: 'flex-end', marginTop: 8 }}>
            <Button variant="secondary" onClick={() => setModalOpen(false)}>
              {t('cancel')}
            </Button>
            <Button type="submit" loading={saveMutation.isPending}>
              {editingId ? t('saveChanges') : t('createCampaignBtn')}
            </Button>
          </div>
        </form>
      </Modal>

      <Modal
        open={Boolean(eventsCampaign)}
        wide
        title={t('telemetryEventsModal', { title: eventsCampaign?.title ?? '' })}
        onClose={() => setEventsCampaign(null)}
      >
        {eventsQuery.isLoading ? (
          <Skeleton height={160} />
        ) : eventsQuery.error ? (
          <ErrorBanner message={parseApiError(eventsQuery.error)} />
        ) : (eventsQuery.data?.items.length ?? 0) === 0 ? (
          <EmptyState title={t('noEventsTitle')} description={t('noEventsDesc')} />
        ) : (
          <DataTable
            rowKey={(e) => e.id}
            data={eventsQuery.data?.items ?? []}
            columns={[
              { key: 'user', header: t('studentLabel'), render: (e) => e.userEmail },
              { key: 'type', header: t('eventHeader'), render: (e) => <Badge tone={e.eventType === 'Click' ? 'success' : 'neutral'}>{translateEnum(e.eventType)}</Badge> },
              { key: 'date', header: t('occurredHeader'), render: (e) => formatDate(e.occurredAtUtc) },
            ]}
          />
        )}
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        danger
        title={t('deleteCampaignModal')}
        message={t('deleteCampaignConfirmMsg', { title: deleteTarget?.title ?? '' })}
        confirmLabel={t('deleteCampaignBtn')}
        loading={deleteMutation.isPending}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={() => deleteTarget && deleteMutation.mutate(deleteTarget.id)}
      />
    </div>
  );
}
