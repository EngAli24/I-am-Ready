# I AM READY — Unified Design System

**Visual Source of Truth:** SRS Pages 18–21 (`Overview`, `Profile Settings`, `Subscription Management`, `Achievements`, `Resource Library`, `Quiz Interface`, `Practical Work`, `My Learning — Course Details`) & UX Requirements (Page 22).  
**Default Theme:** Dark Mode (`[data-theme="dark"]`).  
**Supported Themes:** Dark Mode & Light Mode (persisted across sessions; full parity across Student, Instructor, and Admin modules).

---

## 1. Color Tokens (`src/styles/tokens.css`)

```css
:root,
[data-theme="dark"] {
  --background: #080D13;
  --sidebar: #0D131D;
  --surface: #101720;
  --surface-secondary: #111A24;
  --surface-elevated: #15202C;
  --surface-hover: #172330;

  --primary: #00D4E8;
  --primary-hover: #22E1F4;
  --primary-muted: rgba(0, 212, 232, 0.12);
  --primary-border: rgba(0, 212, 232, 0.30);
  --on-primary: #06131B;

  --text-primary: #EAF0F6;
  --text-secondary: #8292A5;
  --text-muted: #5B6B7D;

  --border: #1B2633;
  --border-strong: #263547;

  --success: #00D6A0;
  --success-muted: rgba(0, 214, 160, 0.14);
  --warning: #F5B749;
  --warning-muted: rgba(245, 183, 73, 0.14);
  --danger: #E85D75;
  --danger-muted: rgba(232, 93, 117, 0.14);

  --shadow-sm: 0 1px 2px rgba(0, 0, 0, 0.25);
  --shadow-md: 0 8px 24px rgba(0, 0, 0, 0.40);
}

[data-theme="light"] {
  --background: #F4F7FA;
  --sidebar: #FFFFFF;
  --surface: #FFFFFF;
  --surface-secondary: #F8FAFC;
  --surface-elevated: #EFF4F8;
  --surface-hover: #EBF1F6;

  --primary: #0099AD;
  --primary-hover: #008294;
  --primary-muted: rgba(0, 153, 173, 0.10);
  --primary-border: rgba(0, 153, 173, 0.30);
  --on-primary: #FFFFFF;

  --text-primary: #0F172A;
  --text-secondary: #475569;
  --text-muted: #64748B;

  --border: #E2E8F0;
  --border-strong: #CBD5E1;

  --success: #059669;
  --success-muted: rgba(5, 150, 105, 0.12);
  --warning: #D97706;
  --warning-muted: rgba(217, 119, 6, 0.12);
  --danger: #DC2626;
  --danger-muted: rgba(220, 38, 38, 0.12);

  --shadow-sm: 0 1px 2px rgba(15, 23, 42, 0.05);
  --shadow-md: 0 8px 24px rgba(15, 23, 42, 0.08);
}
```

**Rule:** Hardcoded hex colors are prohibited inside feature CSS modules; every component references CSS variables.

---

## 2. Typography & Scale

- **Primary UI Font:** `'Plus Jakarta Sans', 'Inter', -apple-system, BlinkMacSystemFont, sans-serif` (clean geometric SaaS clarity matching SRS screenshots).
- **Code / Monospace Font:** `'JetBrains Mono', 'Fira Code', monospace` (used in Practical Work code editor, course codes, receipt numbers, and quiz countdown timers).
- **Scale:**
  - Page Display Title (`h1`): `1.75rem` (28px), weight `700`, letter-spacing `-0.02em`, line-height `1.2`
  - Section Heading (`h2`): `1.0625rem` (17px), weight `600`
  - KPI Metric Figure: `1.875rem` (30px), weight `700`, `font-variant-numeric: tabular-nums`
  - Body: `0.875rem` (14px), weight `400/500`, line-height `1.55`
  - Secondary / Subtitle: `0.8125rem` (13px), color `--text-secondary`
  - Eyebrow / Sidebar Group Label: `0.6875rem` (11px), weight `600`, letter-spacing `0.08em`, uppercase

---

## 3. Spacing, Radii & Layout Grid

- **Base unit:** `4px` (`--space-1: 4px`, `--space-2: 8px`, `--space-3: 12px`, `--space-4: 16px`, `--space-5: 20px`, `--space-6: 24px`, `--space-8: 32px`)
- **Radii:**
  - Cards & Panels: `10px` (`--radius-lg`)
  - Inputs, Selects, Buttons, Nav Items: `8px` (`--radius-md`)
  - Pills / Badges: `9999px` (`--radius-full`)
- **Shell Geometry (matching SRS Pages 18–21):**
  - Left Sidebar: fixed `236px` width on desktop (`>= 1024px`), collapsible slide-over drawer on tablet/mobile (`< 1024px`).
  - Top Header Bar: `56px` height, `1px solid var(--border)` bottom divider.
  - Main Content Container: `max-width: 1120px`, `padding: 28px 32px` on desktop, `20px 16px` on mobile.

---

## 4. Persistent Shell & Role-Based Navigation

### Sidebar Anatomy
1. **Brand Block**: Cyan square badge (`30x30px`) + `I Am Ready` + Role subtitle (`STUDENT PLATFORM` | `INSTRUCTOR PORTAL` | `ADMIN CONSOLE`).
2. **Navigation Groups**:
   - **Student (`WORKSPACE` & `YOUR SPACE`)**:
     - `WORKSPACE`: `Overview`, `My learning`, `Practical work`, `Quizzes` (with live badge count)
     - `YOUR SPACE`: `Resource library`, `Achievements`
     - **Bottom Docked**: `Pro plan` promo card (links to `/app/student/subscription`) + User Profile Footer (`Avatar`, `Full Name`, `Email`, quick menu for Profile / Theme / Logout).
   - **Instructor**:
     - `TEACHING`: `Dashboard`, `My courses`, `Question bank`, `Quizzes`
     - `ASSESSMENT`: `Submissions`, `Reports`
     - **Bottom Docked**: User Profile Footer + Theme / Logout.
   - **Admin**:
     - `OVERVIEW`: `Dashboard`, `Reports`
     - `CATALOG & REVIEW`: `Users & roles`, `Tracks & courses`, `Approvals`, `Quizzes`
     - `COMMERCIAL & ADS`: `Plans & billing`, `Campaigns`
     - **Bottom Docked**: User Profile Footer + Theme / Logout.

### Top Header Bar
- **Left**: Breadcrumb context (`STUDENT DASHBOARD  Overview`, `ADMIN CONSOLE  Approvals`, etc.).
- **Right**: Semester indicator (`SPRING SEMESTER · 2026` + green live dot), sync/status pill (`Progress synced`), Theme toggle (`Sun`/`Moon` button with accessible `aria-label`), and Notification bell with unread badge popover.

---

## 5. Core Component Specifications

- **Page Header**: Optional cyan dot + category label (`• ACCOUNT`), `h1` title, secondary subtitle, and right-aligned action button(s).
- **Cards**: `background: var(--surface)`, `1px solid var(--border)`, `border-radius: 10px`, `padding: 20px–24px`, minimal shadow.
- **Buttons**:
  - `Primary`: `background: var(--primary)`, `color: var(--on-primary)`, bold `600`, `height: 38px`, `padding: 0 16px`.
  - `Secondary / Ghost`: `background: var(--surface-elevated)`, `border: 1px solid var(--border-strong)`, `color: var(--text-primary)`.
  - `Danger Outlined` (matching `Cancel plan` on SRS p.19): `background: transparent`, `border: 1px solid rgba(232,93,117,0.45)`, `color: var(--danger)`.
- **Data Tables**: Compact dark/light header (`11px` uppercase `--text-muted`), `1px solid var(--border)` row dividers, right-aligned numeric/EGP columns, tabular numbers, clear row actions, and server-backed pagination bar.
- **Inputs & Selects**: `background: var(--background)` (or `--surface-secondary`), `1px solid var(--border)`, `height: 40px`, focus ring `0 0 0 2px var(--primary-muted)` + `border-color: var(--primary)`.
- **Badges & Status Pills (Accessible — never color-only, SRS §35.6.11)**: Every status pill pairs color + icon + clear label (`Approved`, `Pending`, `Cancelled`, `Free`, `Premium`, `Accepted`, `Needs Revision`, `Paid`, `Failed`, `Active`, `Expired`).
- **Modals & Confirm Dialogs**: Centered overlay (`rgba(4, 8, 12, 0.72)` backdrop), `1px solid var(--border-strong)`, keyboard `Esc` close, focus trap, explicit destructive action confirmation.
- **Loading, Empty & Error States**:
  - **Loading**: Shimmer skeleton matching card/table geometry (no jarring layout shifts).
  - **Empty**: Centered icon, concise explanation, and clear primary CTA (e.g., *"No enrolled courses yet — Browse catalog"*).
  - **Error**: Non-apologetic, actionable message + `Retry` trigger.

---

## 6. Responsive Breakpoints

- **`>= 1024px` (Desktop / Laptop)**: Persistent `236px` left sidebar, 2–4 column KPI grids, 2-column form grids.
- **`768px – 1023px` (Tablet)**: Collapsible drawer sidebar triggered from top header, 2-column KPI grids, scrollable data tables.
- **`< 768px` (Mobile)**: Hamburger drawer navigation, single-column KPI & form stacks, card-stacked table fallback or horizontal scroll container, sticky submit bar on Quiz Runner and Practical Work.
