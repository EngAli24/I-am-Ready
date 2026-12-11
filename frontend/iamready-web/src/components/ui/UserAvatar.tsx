import { useEffect, useState } from 'react';
import { apiClient } from '../../services/apiClient';
import { getInitials } from '../../utils/formatters';

export function UserAvatar({
  firstName,
  lastName,
  photoUrl,
  size = 34,
  fontSize = 12,
  className = '',
}: {
  firstName?: string;
  lastName?: string;
  photoUrl?: string | null;
  size?: number;
  fontSize?: number;
  className?: string;
}) {
  const [loaded, setLoaded] = useState<{ sourceUrl: string; objectUrl: string } | null>(null);

  useEffect(() => {
    if (!photoUrl) return;

    let cancelled = false;
    let objectUrl: string | null = null;
    const relativePath = photoUrl.startsWith('/api/') ? photoUrl.slice(4) : photoUrl;

    apiClient
      .get<Blob>(relativePath, { responseType: 'blob' })
      .then((res) => {
        if (cancelled) return;
        objectUrl = URL.createObjectURL(res.data);
        setLoaded({ sourceUrl: photoUrl, objectUrl });
      })
      .catch(() => {
        if (!cancelled) setLoaded(null);
      });

    return () => {
      cancelled = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [photoUrl]);

  const initials = getInitials(firstName, lastName);
  const fullName = [firstName, lastName].filter(Boolean).join(' ') || 'User avatar';
  const activeSrc = photoUrl && loaded?.sourceUrl === photoUrl ? loaded.objectUrl : null;

  if (activeSrc) {
    return (
      <img
        src={activeSrc}
        alt={fullName}
        className={className}
        style={{
          width: size,
          height: size,
          borderRadius: '50%',
          objectFit: 'cover',
          border: '1px solid var(--primary-border)',
          flexShrink: 0,
        }}
      />
    );
  }

  return (
    <div
      className={className}
      aria-label={fullName}
      style={{
        width: size,
        height: size,
        borderRadius: '50%',
        background: 'var(--primary-muted)',
        border: '1px solid var(--primary-border)',
        color: 'var(--primary)',
        display: 'grid',
        placeItems: 'center',
        fontWeight: 700,
        fontSize,
        flexShrink: 0,
      }}
    >
      {initials}
    </div>
  );
}
