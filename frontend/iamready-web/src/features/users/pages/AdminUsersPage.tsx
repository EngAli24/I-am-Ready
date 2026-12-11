import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Shield } from 'lucide-react';
import { useState } from 'react';
import {
  Badge,
  Button,
  Card,
  ConfirmDialog,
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
import { useAuth } from '../../auth/AuthContext';
import { useI18n } from '../../../i18n/I18nContext';
import type { PagedResult, UserRole, UserStatus, UserSummary } from '../../../types/api';

interface RoleDto {
  id: string;
  name: string;
  userCount: number;
}

export default function AdminUsersPage() {
  const { user: currentUser } = useAuth();
  const { t, translateEnum, formatDate } = useI18n();
  const qc = useQueryClient();
  const { pushToast } = useToast();
  const [deactivateTarget, setDeactivateTarget] = useState<UserSummary | null>(null);

  const [roleFilter, setRoleFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [search, setSearch] = useState('');
  const [createOpen, setCreateOpen] = useState(false);

  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<UserRole>('Instructor');
  const [collegeDetails, setCollegeDetails] = useState('Faculty of Computers & AI');

  const { data: users, isLoading, error, refetch } = useQuery({
    queryKey: ['admin', 'users', roleFilter, statusFilter, search],
    queryFn: async () => {
      const p = new URLSearchParams({ pageSize: '50' });
      if (roleFilter) p.set('role', roleFilter);
      if (statusFilter) p.set('status', statusFilter);
      if (search.trim()) p.set('search', search.trim());
      return (await apiClient.get<PagedResult<UserSummary>>(`/users?${p.toString()}`)).data;
    },
  });

  const { data: roles } = useQuery({
    queryKey: ['admin', 'roles'],
    queryFn: async () => (await apiClient.get<RoleDto[]>('/roles')).data,
  });

  const createUserMutation = useMutation({
    mutationFn: async () =>
      apiClient.post('/users', {
        firstName,
        lastName,
        email,
        password,
        role,
        collegeDetails,
        academicYear: role === 'Student' ? 1 : null,
        semester: role === 'Student' ? 1 : null,
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'users'] });
      qc.invalidateQueries({ queryKey: ['admin', 'roles'] });
      setCreateOpen(false);
      setFirstName('');
      setLastName('');
      setEmail('');
      setPassword('');
      pushToast(t('userCreatedToast'), 'success');
    },
    onError: (err) => pushToast(parseApiError(err), 'error'),
  });

  const toggleStatusMutation = useMutation({
    mutationFn: async ({ id, status }: { id: string; status: UserStatus }) =>
      apiClient.patch(`/users/${id}/status`, { status }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'users'] });
      setDeactivateTarget(null);
      pushToast(t('userStatusUpdatedToast'), 'success');
    },
    onError: (err) => {
      setDeactivateTarget(null);
      pushToast(parseApiError(err), 'error');
    },
  });

  const handleCreateUser = () => {
    if (!firstName.trim() || !lastName.trim() || !email.includes('@') || password.length < 8) {
      pushToast(t('userInvalidError'), 'error');
      return;
    }
    createUserMutation.mutate();
  };

  const changeRoleMutation = useMutation({
    mutationFn: async ({ id, newRole }: { id: string; newRole: UserRole }) =>
      apiClient.put(`/users/${id}/role`, { role: newRole }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['admin', 'users'] });
      qc.invalidateQueries({ queryKey: ['admin', 'roles'] });
      pushToast(t('userRoleUpdatedToast'), 'success');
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
            {t('identityGovernanceEyebrow')}
          </span>
          <h1 className="page-title">{t('adminUsersTitle')}</h1>
          <p className="page-subtitle">{t('adminUsersSubtitle')}</p>
        </div>
        <Button onClick={() => setCreateOpen(true)}>
          <Plus size={15} /> {t('createUserBtn')}
        </Button>
      </div>

      {roles ? (
        <div className="grid-3">
          {roles.map((r) => (
            <Card key={r.id}>
              <div className="row-between">
                <span className="row-gap" style={{ fontWeight: 600 }}>
                  <Shield size={15} color="var(--primary)" /> {translateEnum(r.name)}
                </span>
                <Badge tone="primary">{t('usersCountBadge', { count: r.userCount })}</Badge>
              </div>
            </Card>
          ))}
        </div>
      ) : null}

      <Card>
        <div className="grid-3">
          <Input placeholder={t('searchUsersPlaceholder')} value={search} onChange={(e) => setSearch(e.target.value)} />
          <Select value={roleFilter} onChange={(e) => setRoleFilter(e.target.value)}>
            <option value="">{t('allRoles')}</option>
            <option value="Student">{t('roleStudent')}</option>
            <option value="Instructor">{t('roleInstructor')}</option>
            <option value="Admin">{t('roleAdmin')}</option>
          </Select>
          <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">{t('allStatuses')}</option>
            <option value="Active">{t('enumActive')}</option>
            <option value="Inactive">{t('enumInactive')}</option>
          </Select>
        </div>
      </Card>

      <Card>
        <DataTable
          rowKey={(u) => u.id}
          data={users?.items ?? []}
          columns={[
            {
              key: 'name',
              header: t('userHeader'),
              render: (u) => (
                <div>
                  <strong>
                    {u.firstName} {u.lastName}
                  </strong>
                  <div style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{u.email}</div>
                </div>
              ),
            },
            {
              key: 'role',
              header: t('roleHeader'),
              render: (u) => (
                <Select
                  aria-label={`${t('roleHeader')} ${u.email}`}
                  value={u.role}
                  disabled={currentUser?.id === u.id}
                  onChange={(e) => changeRoleMutation.mutate({ id: u.id, newRole: e.target.value as UserRole })}
                >
                  <option value="Student">{t('roleStudent')}</option>
                  <option value="Instructor">{t('roleInstructor')}</option>
                  <option value="Admin">{t('roleAdmin')}</option>
                </Select>
              ),
            },
            { key: 'status', header: t('statusLabel'), render: (u) => <StatusPill status={u.status} /> },
            { key: 'created', header: t('joinedHeader'), render: (u) => formatDate(u.createdAtUtc) },
            {
              key: 'act',
              header: '',
              align: 'right',
              render: (u) => (
                <Button
                  size="sm"
                  variant={u.status === 'Active' ? 'danger' : 'secondary'}
                  disabled={currentUser?.id === u.id && u.status === 'Active'}
                  onClick={() => {
                    if (u.status === 'Active') {
                      setDeactivateTarget(u);
                    } else {
                      toggleStatusMutation.mutate({ id: u.id, status: 'Active' });
                    }
                  }}
                >
                  {u.status === 'Active' ? t('deactivateBtn') : t('activateBtn')}
                </Button>
              ),
            },
          ]}
        />
      </Card>

      <Modal open={createOpen} title={t('createUserModal')} onClose={() => setCreateOpen(false)}>
        <div className="stack-md">
          <div className="grid-2">
            <Input label={t('firstName')} value={firstName} onChange={(e) => setFirstName(e.target.value)} />
            <Input label={t('lastName')} value={lastName} onChange={(e) => setLastName(e.target.value)} />
          </div>
          <Input label={t('emailAddress')} type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
          <Input label={t('temporaryPasswordLabel')} type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
          <div className="grid-2">
            <Select label={t('roleHeader')} value={role} onChange={(e) => setRole(e.target.value as UserRole)}>
              <option value="Instructor">{t('roleInstructor')}</option>
              <option value="Student">{t('roleStudent')}</option>
              <option value="Admin">{t('roleAdmin')}</option>
            </Select>
            <Input label={t('departmentCollegeLabel')} value={collegeDetails} onChange={(e) => setCollegeDetails(e.target.value)} />
          </div>
          <Button onClick={handleCreateUser} loading={createUserMutation.isPending}>
            {t('createUserBtn')}
          </Button>
        </div>
      </Modal>

      <ConfirmDialog
        open={Boolean(deactivateTarget)}
        danger
        title={t('deactivateUserModal')}
        message={t('deactivateUserConfirmMsg', { email: deactivateTarget?.email ?? '' })}
        confirmLabel={t('deactivateBtn')}
        loading={toggleStatusMutation.isPending}
        onCancel={() => setDeactivateTarget(null)}
        onConfirm={() => {
          if (deactivateTarget) {
            toggleStatusMutation.mutate({ id: deactivateTarget.id, status: 'Inactive' });
          }
        }}
      />
    </div>
  );
}
