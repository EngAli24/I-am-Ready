import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Bookmark,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Circle,
  Download,
  ExternalLink,
  FileText,
} from 'lucide-react';
import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  ErrorBanner,
  Skeleton,
  StatusPill,
  useToast,
} from '../../../components/ui/UiPrimitives';
import { apiClient, parseApiError } from '../../../services/apiClient';
import { useI18n } from '../../../i18n/I18nContext';
import { isSafeHttpUrl } from '../../../utils/formatters';
import type { CourseDetail, CourseProgressDto, MaterialDto, PagedResult } from '../../../types/api';

export default function CourseDetailPage() {
  const { courseId } = useParams<{ courseId: string }>();
  const { t, isRtl, formatMinutesLabel } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [openChapterIds, setOpenChapterIds] = useState<Record<string, boolean>>({});

  const { data: course, isLoading, error, refetch } = useQuery({
    queryKey: ['courses', courseId],
    queryFn: async () => (await apiClient.get<CourseDetail>(`/courses/${courseId}`)).data,
    enabled: !!courseId,
  });

  const { data: progress } = useQuery({
    queryKey: ['progress', 'course', courseId],
    queryFn: async () => (await apiClient.get<CourseProgressDto>(`/progress/courses/${courseId}`)).data,
    enabled: !!courseId,
  });

  const { data: materials } = useQuery({
    queryKey: ['materials', 'course', courseId],
    queryFn: async () =>
      (await apiClient.get<PagedResult<MaterialDto>>(`/materials?courseId=${courseId}&pageSize=100`)).data,
    enabled: !!courseId,
  });

  const enrollMutation = useMutation({
    mutationFn: async () => apiClient.post('/enrollments', { courseId }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['courses', courseId] });
      qc.invalidateQueries({ queryKey: ['enrollments'] });
      pushToast(t('enrolledToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const toggleBookmarkMutation = useMutation({
    mutationFn: async ({ materialId, value }: { materialId: string; value: boolean }) =>
      apiClient.put(`/progress/materials/${materialId}/bookmark`, { value }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['materials'] }),
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const toggleCompleteMutation = useMutation({
    mutationFn: async ({ materialId, value }: { materialId: string; value: boolean }) =>
      apiClient.put(`/progress/materials/${materialId}/complete`, { value }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['materials'] });
      qc.invalidateQueries({ queryKey: ['progress', 'course', courseId] });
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

  if (isLoading) return <Skeleton height={340} />;
  if (error || !course) return <ErrorBanner message={parseApiError(error)} onRetry={() => refetch()} />;

  const allMats = materials?.items ?? [];
  const totalMatsCount = allMats.length;
  const unchapteredMats = allMats.filter((m) => !m.chapterId);

  return (
    <div className="stack-lg">
      <div className="page-header">
        <div>
          <span className="eyebrow">
            <span className="eyebrow-dot" />
            {t('courseDetailsEyebrow', { code: course.code })}
          </span>
          <h1 className="page-title">{course.title}</h1>
          <p className="page-subtitle">{course.description}</p>
        </div>

        <div className="row-gap">
          <Link to="/app/student/learning">
            <Button variant="secondary" size="sm">
              {t('backToCourses')}
            </Button>
          </Link>
          {!course.isEnrolled ? (
            <Button onClick={() => enrollMutation.mutate()} loading={enrollMutation.isPending}>
              {t('enrollInCourse')}
            </Button>
          ) : (
            <Badge tone="success">{t('enrolled')}</Badge>
          )}
        </div>
      </div>

      {/* 3 Metric Cards matching SRS Page 21 */}
      <div className="grid-3">
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('creditHours')}</div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 6 }}>
            {course.creditHours.toFixed(1)}{' '}
            <span style={{ fontSize: 13, fontWeight: 400, color: 'var(--text-secondary)' }}>{t('creditsUnit')}</span>
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('courseProgress')}</div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 6 }}>
            {progress?.overallPercent ?? 0}%
          </div>
        </Card>
        <Card>
          <div style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{t('estimatedTime')}</div>
          <div className="tabular-nums" style={{ fontSize: 28, fontWeight: 700, marginTop: 6 }}>
            {formatMinutesLabel(course.estimatedMinutes)}
          </div>
        </Card>
      </div>

      {/* Chapters Accordion matching SRS Page 21 */}
      <Card
        title={t('chapters')}
        subtitle={t('chaptersSubtitle', { materials: totalMatsCount, chapters: course.chapters.length })}
        action={<Badge tone="primary">{t('percentComplete', { percent: progress?.overallPercent ?? 0 })}</Badge>}
      >
        {course.chapters.length === 0 && unchapteredMats.length === 0 ? (
          <EmptyState
            icon={FileText}
            title={t('noChaptersTitle')}
            description={t('noChaptersDesc')}
          />
        ) : (
          <div className="stack-sm">
            {course.chapters.map((ch, idx) => {
              const isOpen = openChapterIds[ch.id] ?? idx === 0;
              const chapterMats = allMats.filter((m) => m.chapterId === ch.id);
              return (
                <div
                  key={ch.id}
                  style={{
                    border: '1px solid var(--border)',
                    borderRadius: 'var(--radius-md)',
                    background: 'var(--surface-secondary)',
                    overflow: 'hidden',
                  }}
                >
                  <button
                    type="button"
                    onClick={() => setOpenChapterIds((prev) => ({ ...prev, [ch.id]: !isOpen }))}
                    className="row-between"
                    style={{
                      width: '100%',
                      padding: '13px 16px',
                      background: 'transparent',
                      border: 'none',
                      cursor: 'pointer',
                      textAlign: 'start',
                    }}
                  >
                    <div className="row-gap">
                      <span className="mono" style={{ color: 'var(--primary)', fontWeight: 600 }}>
                        {ch.number.toString().padStart(2, '0')}
                      </span>
                      <span style={{ fontWeight: 600 }}>
                        {t('chapterNumberTitle', { num: ch.number.toString().padStart(2, '0'), title: ch.title })}
                      </span>
                    </div>
                    <div className="row-gap">
                      <span style={{ fontSize: 12, color: 'var(--text-muted)' }}>{t('itemsCount', { count: chapterMats.length })}</span>
                      {isOpen ? <ChevronDown size={16} /> : <ChevronRight size={16} style={isRtl ? { transform: 'scaleX(-1)' } : undefined} />}
                    </div>
                  </button>

                  {isOpen ? (
                    <div className="stack-sm" style={{ padding: '0 16px 14px' }}>
                      {chapterMats.length === 0 ? (
                        <p style={{ fontSize: 12.5, color: 'var(--text-muted)', padding: '6px 0' }}>
                          {t('noChapterMaterials')}
                        </p>
                      ) : (
                        chapterMats.map((m) => (
                          <MaterialRow
                            key={m.id}
                            material={m}
                            onDownload={() => handleDownload(m)}
                            onBookmark={() => toggleBookmarkMutation.mutate({ materialId: m.id, value: !m.isBookmarked })}
                            onComplete={() => toggleCompleteMutation.mutate({ materialId: m.id, value: !m.isCompleted })}
                          />
                        ))
                      )}
                    </div>
                  ) : null}
                </div>
              );
            })}

            {unchapteredMats.length > 0 ? (
              <div className="stack-sm" style={{ marginTop: 8 }}>
                <div style={{ fontSize: 12, fontWeight: 600, color: 'var(--text-secondary)' }}>{t('generalCourseMaterials')}</div>
                {unchapteredMats.map((m) => (
                  <MaterialRow
                    key={m.id}
                    material={m}
                    onDownload={() => handleDownload(m)}
                    onBookmark={() => toggleBookmarkMutation.mutate({ materialId: m.id, value: !m.isBookmarked })}
                    onComplete={() => toggleCompleteMutation.mutate({ materialId: m.id, value: !m.isCompleted })}
                  />
                ))}
              </div>
            ) : null}
          </div>
        )}
      </Card>
    </div>
  );
}

function MaterialRow({
  material,
  onDownload,
  onBookmark,
  onComplete,
}: {
  material: MaterialDto;
  onDownload: () => void;
  onBookmark: () => void;
  onComplete: () => void;
}) {
  const { t, translateEnum } = useI18n();
  return (
    <div
      className="row-between"
      style={{
        padding: '11px 14px',
        borderRadius: 'var(--radius-md)',
        border: '1px solid var(--border)',
        background: 'var(--surface)',
      }}
    >
      <div className="row-gap">
        <FileText size={16} color="var(--text-secondary)" />
        <div>
          <div style={{ fontWeight: 600, fontSize: 13.5 }}>{material.title}</div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
            {translateEnum(material.type)} · {t('viewsCount', { count: material.viewCount })}
          </div>
        </div>
      </div>

      <div className="row-gap">
        <StatusPill status={material.accessLevel} />
        <Button variant="ghost" size="sm" onClick={onBookmark} aria-label={t('toggleBookmarkAria')} title={t('toggleBookmarkAria')}>
          <Bookmark size={15} color={material.isBookmarked ? 'var(--primary)' : 'var(--text-secondary)'} fill={material.isBookmarked ? 'var(--primary)' : 'none'} />
        </Button>
        <Button variant="ghost" size="sm" onClick={onComplete} aria-label={t('toggleCompleteAria')} title={t('toggleCompleteAria')}>
          {material.isCompleted ? (
            <CheckCircle2 size={16} color="var(--success)" />
          ) : (
            <Circle size={16} color="var(--text-secondary)" />
          )}
        </Button>
        <Button variant="secondary" size="sm" onClick={onDownload}>
          {material.isExternalLink ? <ExternalLink size={14} /> : <Download size={14} />}
          {material.isExternalLink ? t('open') : t('download')}
        </Button>
      </div>
    </div>
  );
}
