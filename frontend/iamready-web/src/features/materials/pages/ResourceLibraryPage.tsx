import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bookmark, CheckCircle2, Download, ExternalLink, FileText, FolderOpen } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorBanner,
  Input,
  Select,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import { isSafeHttpUrl } from '../../../utils/formatters';
import type { CourseSummary, MaterialDto, PagedResult, TagDto } from '../../../types/api';

export default function ResourceLibraryPage() {
  const { t, translateEnum } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();

  const [search, setSearch] = useState('');
  const [type, setType] = useState('');
  const [accessLevel, setAccessLevel] = useState('');
  const [courseId, setCourseId] = useState('');
  const [tagId, setTagId] = useState('');
  const [bookmarkedOnly, setBookmarkedOnly] = useState(false);

  const { data: tags } = useQuery({
    queryKey: ['tags'],
    queryFn: async () => (await apiClient.get<TagDto[]>('/tags')).data,
  });

  const { data: courses } = useQuery({
    queryKey: ['courses', 'mini'],
    queryFn: async () => (await apiClient.get<PagedResult<CourseSummary>>('/courses?pageSize=50')).data,
  });

  const { data: materials, isLoading, error, refetch } = useQuery({
    queryKey: ['materials', 'library', search, type, accessLevel, courseId, tagId, bookmarkedOnly],
    queryFn: async () => {
      const params = new URLSearchParams({ pageSize: '50' });
      if (search.trim()) params.set('search', search.trim());
      if (type) params.set('type', type);
      if (accessLevel) params.set('accessLevel', accessLevel);
      if (courseId) params.set('courseId', courseId);
      if (tagId) params.set('tagIds', tagId);
      if (bookmarkedOnly) params.set('bookmarkedOnly', 'true');
      return (await apiClient.get<PagedResult<MaterialDto>>(`/materials?${params.toString()}`)).data;
    },
  });

  const bookmarkMutation = useMutation({
    mutationFn: async ({ materialId, value }: { materialId: string; value: boolean }) =>
      apiClient.put(`/progress/materials/${materialId}/bookmark`, { value }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['materials'] }),
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const completeMutation = useMutation({
    mutationFn: async ({ materialId, value }: { materialId: string; value: boolean }) =>
      apiClient.put(`/progress/materials/${materialId}/complete`, { value }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['materials'] });
      qc.invalidateQueries({ queryKey: ['dashboard', 'student'] });
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  async function handleDownload(material: MaterialDto) {
    try {
      if (material.isExternalLink) {
        const res = await apiClient.get<{ externalUrl: string }>(`/materials/${material.id}/download`);
        if (!isSafeHttpUrl(res.data.externalUrl)) {
          pushToast(t('unsafeExternalUrl'), 'error');
          return;
        }
        window.open(res.data.externalUrl, '_blank', 'noopener,noreferrer');
      } else {
        const res = await apiClient.get(`/materials/${material.id}/download`, { responseType: 'blob' });
        const url = URL.createObjectURL(res.data);
        const a = document.createElement('a');
        a.href = url;
        a.download = material.originalFileName || `${material.title}.pdf`;
        a.click();
        URL.revokeObjectURL(url);
      }
      qc.invalidateQueries({ queryKey: ['materials'] });
    } catch (err) {
      pushToast(parseApiError(err), 'error');
    }
  }

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('navYourSpace')}
          </span>
          <h1 className="page-title">{t('resourceLibraryTitle')}</h1>
          <p className="page-subtitle">{t('resourceLibrarySubtitle')}</p>
        </div>
        <Button
          variant={bookmarkedOnly ? 'primary' : 'secondary'}
          size="sm"
          aria-pressed={bookmarkedOnly}
          onClick={() => setBookmarkedOnly((v) => !v)}
        >
          <Bookmark size={14} />
          {bookmarkedOnly ? t('bookmarkedOnly') : t('bookmarkedOnly')}
        </Button>
      </div>

      {/* Filter Bar matching SRS Page 20 */}
      <Card>
        <div className="grid-4">
          <Input
            id="lib-search"
            aria-label={t('searchMaterialsPlaceholder')}
            placeholder={t('searchMaterialsPlaceholder')}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
          <Select id="lib-type" aria-label={t('filterByTypeAria')} value={type} onChange={(e) => setType(e.target.value)}>
            <option value="">{t('allTypes')}</option>
            <option value="Lecture">{t('enumLecture')}</option>
            <option value="Syllabus">{t('enumSyllabus')}</option>
            <option value="PastExam">{t('enumPastExam')}</option>
            <option value="Reference">{t('enumReference')}</option>
            <option value="CodeTemplate">{t('enumCodeTemplate')}</option>
          </Select>
          <Select id="lib-access" aria-label={t('filterByAccessAria')} value={accessLevel} onChange={(e) => setAccessLevel(e.target.value)}>
            <option value="">{t('allAccessLevels')}</option>
            <option value="Free">{t('enumFree')}</option>
            <option value="Premium">{t('enumPremium')}</option>
          </Select>
          <Select id="lib-course" aria-label={t('filterByCourseAria')} value={courseId} onChange={(e) => setCourseId(e.target.value)}>
            <option value="">{t('allCourses')}</option>
            {courses?.items.map((c) => (
              <option key={c.id} value={c.id}>
                {c.code} · {c.title}
              </option>
            ))}
          </Select>
        </div>
        {tags && tags.length > 0 ? (
          <div className="row-gap" style={{ marginTop: 12 }}>
            <span style={{ fontSize: 12, color: 'var(--text-muted)' }}>{t('tagsLabel')}</span>
            <Button size="sm" variant={tagId === '' ? 'primary' : 'ghost'} onClick={() => setTagId('')}>
              {t('all')}
            </Button>
            {tags.map((tg) => (
              <Button
                key={tg.id}
                size="sm"
                variant={tagId === tg.id ? 'primary' : 'secondary'}
                onClick={() => setTagId((prev) => (prev === tg.id ? '' : tg.id))}
              >
                {tg.name}
              </Button>
            ))}
          </div>
        ) : null}
      </Card>

      {isLoading ? (
        <Skeleton height={240} />
      ) : error ? (
        <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />
      ) : !materials || materials.items.length === 0 ? (
        <EmptyState
          icon={FolderOpen}
          title={t('noMaterialsFound')}
          description={t('noMaterialsFoundDesc')}
        />
      ) : (
        <div className="stack-sm">
          {materials.items.map((m) => (
            <Card key={m.id}>
              <div className="row-between">
                <div className="row-gap">
                  <div
                    style={{
                      width: 36,
                      height: 36,
                      borderRadius: 'var(--radius-md)',
                      background: 'var(--surface-elevated)',
                      border: '1px solid var(--border)',
                      display: 'grid',
                      placeItems: 'center',
                    }}
                  >
                    <FileText size={16} color="var(--text-secondary)" />
                  </div>
                  <div>
                    <div className="row-gap">
                      <strong style={{ fontSize: 14.5 }}>{m.title}</strong>
                      {m.tags.map((tg) => (
                        <Badge key={tg.id} tone="neutral">
                          {tg.name}
                        </Badge>
                      ))}
                    </div>
                    <div style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 2 }}>
                      {translateEnum(m.type)} · {m.courseTitle} ({m.courseCode}) · {t('downloadsCount', { count: m.downloadCount })}
                    </div>
                  </div>
                </div>

                <div className="row-gap">
                  <StatusPill status={m.accessLevel} />
                  <Button
                    variant="ghost"
                    size="sm"
                    onClick={() => bookmarkMutation.mutate({ materialId: m.id, value: !m.isBookmarked })}
                    aria-label={t('toggleBookmarkAria')}
                    aria-pressed={m.isBookmarked}
                  >
                    <Bookmark
                      size={15}
                      color={m.isBookmarked ? 'var(--primary)' : 'var(--text-secondary)'}
                      fill={m.isBookmarked ? 'var(--primary)' : 'none'}
                    />
                  </Button>
                  <Button
                    variant="ghost"
                    size="sm"
                    onClick={() => completeMutation.mutate({ materialId: m.id, value: !m.isCompleted })}
                    aria-label={t('toggleCompleteAria')}
                    aria-pressed={m.isCompleted}
                  >
                    <CheckCircle2 size={15} color={m.isCompleted ? 'var(--success)' : 'var(--text-secondary)'} />
                  </Button>
                  <Button variant="secondary" size="sm" onClick={() => handleDownload(m)}>
                    {m.isExternalLink ? <ExternalLink size={14} /> : <Download size={14} />}
                    {m.isExternalLink ? t('open') : t('download')}
                  </Button>
                </div>
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
