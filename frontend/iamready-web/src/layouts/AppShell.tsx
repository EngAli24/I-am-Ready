import { useQuery } from '@tanstack/react-query';
import {
  ArrowUpRight,
  Award,
  BarChart3,
  Bell,
  BookOpen,
  CheckSquare,
  Code2,
  CreditCard,
  FileCode2,
  FolderOpen,
  GraduationCap,
  HelpCircle,
  Languages,
  LayoutDashboard,
  LogOut,
  Megaphone,
  Menu,
  Moon,
  ShieldCheck,
  Sparkles,
  Sun,
  UserCog,
  Users,
  X,
  type LucideIcon,
} from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../features/auth/AuthContext';
import { useTheme } from '../hooks/useTheme';
import { useI18n } from '../i18n/I18nContext';
import type { TranslationKey } from '../i18n/translations';
import { apiClient } from '../services/apiClient';
import type { NotificationDto, PagedResult, UserRole } from '../types/api';
import { UserAvatar } from '../components/ui/UserAvatar';
import styles from './AppShell.module.css';

interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
}

interface NavGroup {
  label: string;
  items: NavItem[];
}

function getNavConfig(
  role: UserRole,
  t: (key: TranslationKey) => string,
): { subtitle: string; consoleLabel: string; groups: NavGroup[] } {
  if (role === 'Instructor') {
    return {
      subtitle: t('instructorPortal'),
      consoleLabel: t('instructorPortal'),
      groups: [
        {
          label: t('navTeaching'),
          items: [
            { to: '/app/instructor/dashboard', label: t('navDashboard'), icon: LayoutDashboard },
            { to: '/app/instructor/courses', label: t('navMyCourses'), icon: BookOpen },
            { to: '/app/instructor/questions', label: t('navQuestionBank'), icon: HelpCircle },
            { to: '/app/instructor/quizzes', label: t('navQuizzes'), icon: CheckSquare },
          ],
        },
        {
          label: t('navAssessment'),
          items: [
            { to: '/app/instructor/submissions', label: t('navSubmissions'), icon: FileCode2 },
            { to: '/app/instructor/reports', label: t('navReports'), icon: BarChart3 },
          ],
        },
      ],
    };
  }

  if (role === 'Admin') {
    return {
      subtitle: t('adminConsole'),
      consoleLabel: t('adminConsole'),
      groups: [
        {
          label: t('navOverviewGroup'),
          items: [
            { to: '/app/admin/dashboard', label: t('navDashboard'), icon: LayoutDashboard },
            { to: '/app/admin/reports', label: t('navReports'), icon: BarChart3 },
          ],
        },
        {
          label: t('navCatalogReview'),
          items: [
            { to: '/app/admin/users', label: t('navUsersRoles'), icon: Users },
            { to: '/app/admin/academics', label: t('navTracksCourses'), icon: GraduationCap },
            { to: '/app/admin/approvals', label: t('navApprovals'), icon: ShieldCheck },
            { to: '/app/admin/quizzes', label: t('navQuizzes'), icon: HelpCircle },
          ],
        },
        {
          label: t('navCommercialAds'),
          items: [
            { to: '/app/admin/commercial', label: t('navPlansBilling'), icon: CreditCard },
            { to: '/app/admin/campaigns', label: t('navCampaigns'), icon: Megaphone },
          ],
        },
      ],
    };
  }

  return {
    subtitle: t('studentPlatform'),
    consoleLabel: t('studentDashboard'),
    groups: [
      {
        label: t('navWorkspace'),
        items: [
          { to: '/app/student/overview', label: t('navOverview'), icon: LayoutDashboard },
          { to: '/app/student/learning', label: t('navMyLearning'), icon: BookOpen },
          { to: '/app/student/practical', label: t('navPracticalWork'), icon: Code2 },
          { to: '/app/student/quizzes', label: t('navQuizzes'), icon: HelpCircle },
        ],
      },
      {
        label: t('navYourSpace'),
        items: [
          { to: '/app/student/library', label: t('navResourceLibrary'), icon: FolderOpen },
          { to: '/app/student/achievements', label: t('navAchievements'), icon: Award },
        ],
      },
    ],
  };
}

export function AppShell({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const { locale, toggleLocale, t } = useI18n();
  const navigate = useNavigate();
  const location = useLocation();
  const [mobileOpen, setMobileOpen] = useState(false);

  const { data: unreadData } = useQuery({
    queryKey: ['notifications', 'unread-count'],
    queryFn: async () =>
      (await apiClient.get<PagedResult<NotificationDto>>('/notifications?unreadOnly=true&pageSize=1')).data,
    enabled: !!user,
  });

  if (!user) return null;

  const navConfig = getNavConfig(user.role, t);
  const allItems = navConfig.groups.flatMap((g) => g.items);
  const currentTitle =
    allItems.find((i) => location.pathname.startsWith(i.to))?.label ??
    (location.pathname.includes('subscription')
      ? t('proPlan')
      : location.pathname.includes('profile')
        ? t('profileSettings')
        : location.pathname.includes('notifications')
          ? t('notifications')
          : t('navWorkspace'));

  const unreadCount = unreadData?.totalCount ?? 0;

  async function handleLogout() {
    await logout();
    navigate('/login');
  }

  return (
    <div className={styles.shell}>
      <a href="#main-content" className="skip-link">
        {t('skipToContent')}
      </a>
      {mobileOpen ? <div className={styles.mobileOverlay} onClick={() => setMobileOpen(false)} /> : null}

      <aside className={`${styles.sidebar} ${mobileOpen ? styles.sidebarOpen : ''}`} aria-label={t('mainNavLabel')}>
        <div>
          <div className="row-between">
            <Link to="/app" className={styles.brand} onClick={() => setMobileOpen(false)}>
              <div className={styles.brandMark}>IR</div>
              <div>
                <div className={styles.brandTitle}>{t('brandName')}</div>
                <div className={styles.brandSub}>{navConfig.subtitle}</div>
              </div>
            </Link>
            {mobileOpen ? (
              <button className={styles.iconBtn} onClick={() => setMobileOpen(false)} aria-label={t('closeSidebar')}>
                <X size={16} />
              </button>
            ) : null}
          </div>

          {navConfig.groups.map((group) => (
            <div key={group.label} className={styles.navGroup}>
              <div className={styles.navGroupLabel}>{group.label}</div>
              <nav className={styles.navList}>
                {group.items.map((item) => {
                  const Icon = item.icon;
                  return (
                    <NavLink
                      key={item.to}
                      to={item.to}
                      onClick={() => setMobileOpen(false)}
                      className={({ isActive }) =>
                        `${styles.navLink} ${isActive ? styles.navLinkActive : ''}`
                      }
                    >
                      <span className={styles.navLeft}>
                        <Icon size={16} aria-hidden="true" />
                        <span>{item.label}</span>
                      </span>
                    </NavLink>
                  );
                })}
              </nav>
            </div>
          ))}
        </div>

        <div>
          {user.role === 'Student' ? (
            <Link to="/app/student/subscription" className={styles.proCard} onClick={() => setMobileOpen(false)}>
              <div className="row-between" style={{ marginBottom: 4 }}>
                <span className="row-gap" style={{ fontSize: 13, fontWeight: 600 }}>
                  <Sparkles size={14} color="var(--primary)" />
                  {user.activeSubscription?.tier === 'Premium' ? t('proPlanActive') : t('proPlan')}
                </span>
                <ArrowUpRight size={14} color="var(--text-secondary)" />
              </div>
              <p style={{ fontSize: 11.5, color: 'var(--text-secondary)', lineHeight: 1.4 }}>{t('proCardDesc')}</p>
            </Link>
          ) : null}

          <div className={styles.userFooter}>
            <Link
              to="/app/profile"
              className="row-gap"
              style={{ flex: 1, minWidth: 0 }}
              onClick={() => setMobileOpen(false)}
              title={t('profileSettings')}
            >
              <UserAvatar
                firstName={user.firstName}
                lastName={user.lastName}
                photoUrl={user.photoUrl}
                size={34}
                fontSize={12}
              />
              <div style={{ minWidth: 0 }}>
                <div style={{ fontSize: 12.5, fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                  {user.firstName} {user.lastName}
                </div>
                <div style={{ fontSize: 11, color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                  {user.email}
                </div>
              </div>
            </Link>
            <button
              type="button"
              className={styles.iconBtn}
              onClick={() => navigate('/app/profile')}
              aria-label={t('profileSettings')}
              title={t('profileSettings')}
            >
              <UserCog size={14} />
            </button>
            <button
              type="button"
              className={styles.iconBtn}
              onClick={handleLogout}
              aria-label={t('signOut')}
              title={t('signOut')}
            >
              <LogOut size={14} />
            </button>
          </div>
        </div>
      </aside>

      <div className={styles.mainColumn}>
        <header className={styles.topbar}>
          <div className={styles.topbarLeft}>
            <button
              type="button"
              className={styles.menuBtn}
              onClick={() => setMobileOpen(true)}
              aria-label={t('openNavMenu')}
            >
              <Menu size={18} />
            </button>
            <div>
              <div className={styles.breadcrumbLabel}>{navConfig.consoleLabel}</div>
              <div className={styles.breadcrumbPage}>{currentTitle}</div>
            </div>
          </div>

          <div className={styles.topbarRight}>
            <span className={styles.semesterPill}>
              {t('semesterPill')}
              <span className={styles.liveDot} aria-hidden="true" />
            </span>

            <button
              type="button"
              className={styles.iconBtn}
              onClick={toggleLocale}
              aria-label={t('switchLanguage')}
              title={locale === 'en' ? t('switchToArabic') : t('switchToEnglish')}
              style={{ width: 'auto', padding: '0 10px', gap: 6, display: 'inline-flex', fontSize: 12, fontWeight: 600 }}
            >
              <Languages size={14} />
              <span>{locale === 'en' ? 'عربي' : 'EN'}</span>
            </button>

            <button
              type="button"
              className={styles.iconBtn}
              onClick={() => navigate('/app/notifications')}
              aria-label={t('notifications')}
              title={t('notifications')}
            >
              <Bell size={16} />
              {unreadCount > 0 ? (
                <span
                  style={{
                    position: 'absolute',
                    top: -4,
                    insetInlineEnd: -4,
                    background: 'var(--primary)',
                    color: 'var(--on-primary)',
                    borderRadius: '9999px',
                    fontSize: 10,
                    fontWeight: 700,
                    minWidth: 16,
                    height: 16,
                    display: 'grid',
                    placeItems: 'center',
                    padding: '0 4px',
                  }}
                >
                  {unreadCount}
                </span>
              ) : null}
            </button>

            <button
              type="button"
              className={styles.iconBtn}
              onClick={toggleTheme}
              aria-label={theme === 'dark' ? t('switchToLight') : t('switchToDark')}
              title={theme === 'dark' ? t('switchToLight') : t('switchToDark')}
            >
              {theme === 'dark' ? <Sun size={16} /> : <Moon size={16} />}
            </button>
          </div>
        </header>

        <main id="main-content" tabIndex={-1} className={styles.content}>{children}</main>
      </div>
    </div>
  );
}
