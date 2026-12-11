import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path
from playwright.sync_api import sync_playwright

BASE_URL = os.environ.get("E2E_BASE_URL", "http://localhost:5189")
API_URL = os.environ.get("E2E_API_URL", "http://localhost:5050")
SCREENSHOT_DIR = Path(
    os.environ.get("E2E_SCREENSHOT_DIR", str(Path(__file__).resolve().parent / "screenshots"))
)
SCREENSHOT_DIR.mkdir(parents=True, exist_ok=True)


def snap(page, name: str):
    path = SCREENSHOT_DIR / name
    page.screenshot(path=str(path), full_page=True)
    print(f"[SCREENSHOT] {path}")


def assert_no_horizontal_overflow(page, label: str):
    overflow = page.evaluate("() => document.documentElement.scrollWidth - window.innerWidth")
    assert overflow <= 4, f"Horizontal overflow detected at {label}: {overflow}px"


def sign_in(page, email: str, password: str):
    page.goto(f"{BASE_URL}/login", wait_until="domcontentloaded")
    page.locator("#login-email").wait_for(state="visible", timeout=15000)
    page.locator("#login-email").fill(email)
    page.locator("#login-password").fill(password)
    page.get_by_role("button", name="Sign in").click()
    page.wait_for_url("**/app/**", timeout=20000)


def sign_out(page):
    logout_btn = page.get_by_role("button", name="Sign out")
    if logout_btn.count() > 0 and logout_btn.first.is_visible():
        logout_btn.first.click()
    else:
        menu_btn = page.locator("button[aria-label='Open navigation menu']")
        if menu_btn.count() > 0:
            menu_btn.first.click()
        page.get_by_role("button", name="Sign out").first.click()
    page.wait_for_url("**/login", timeout=15000)


def verify_security_boundaries():
    # Unauthenticated access to protected endpoints must fail 401
    for path in ["/api/users", "/api/reports/admin/overview", "/api/notifications"]:
        req = urllib.request.Request(f"{API_URL}{path}")
        try:
            urllib.request.urlopen(req, timeout=5)
            raise AssertionError(f"Expected 401 for unauthenticated GET {path}")
        except urllib.error.HTTPError as err:
            assert err.code == 401, f"Expected 401 for {path}, got {err.code}"


def main():
    console_errors = []
    page_errors = []
    server_5xx = []

    verify_security_boundaries()

    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True)
        context = browser.new_context(viewport={"width": 1440, "height": 900})
        page = context.new_page()

        def on_console(msg):
            if msg.type == "error":
                txt = msg.text
                if "favicon" in txt.lower():
                    return
                if "401 (Unauthorized)" in txt:
                    return
                console_errors.append(txt)

        page.on("console", on_console)
        page.on("pageerror", lambda err: page_errors.append(str(err)))
        page.on(
            "response",
            lambda res: server_5xx.append(f"{res.status} {res.url}") if res.status >= 500 else None,
        )

        try:
            # 1. Login screen + Dark/Light Theme verification + Language Switcher
            page.goto(f"{BASE_URL}/login", wait_until="domcontentloaded")
            page.locator("#login-email").wait_for(state="visible", timeout=15000)
            assert page.locator("html").get_attribute("data-theme") == "dark"
            snap(page, "01-login-dark.png")

            page.get_by_role("button", name="Switch to light mode").click()
            assert page.locator("html").get_attribute("data-theme") == "light"
            page.wait_for_timeout(250)
            snap(page, "02-login-light.png")
            page.get_by_role("button", name="Switch to dark mode").click()
            assert page.locator("html").get_attribute("data-theme") == "dark"

            # 2. Public Student Registration
            unique_email = f"e2e.student.{int(time.time())}@iamready.local"
            page.get_by_role("link", name="Create an account").click()
            page.wait_for_url("**/register")
            page.locator("#reg-first").wait_for(state="visible", timeout=15000)
            page.locator("#reg-first").fill("Salma")
            page.locator("#reg-last").fill("Ibrahim")
            page.locator("#reg-email").fill(unique_email)
            page.locator("#reg-pass").fill("Student#12345")
            page.locator("#reg-college").fill("Cairo Tech · Software Engineering")
            page.locator("#reg-year").select_option("3")
            page.locator("#reg-sem").select_option("1")
            page.get_by_role("button", name="Create account").click()
            page.wait_for_url("**/app/student/overview", timeout=20000)
            page.get_by_text("Active learning tracks").wait_for(state="visible", timeout=15000)
            sign_out(page)

            # 3. Seeded Student Full Flow
            sign_in(page, "student@iamready.local", "Student#12345")
            page.get_by_text("Active learning tracks").wait_for(state="visible", timeout=15000)
            snap(page, "03-student-overview-dark.png")
            assert_no_horizontal_overflow(page, "student-overview-desktop")

            # Arabic Dark & Arabic Light RTL verification on Student Overview
            page.get_by_role("button", name="Switch language").click()
            page.wait_for_timeout(250)
            assert page.locator("html").get_attribute("dir") == "rtl"
            assert page.locator("html").get_attribute("lang") == "ar"
            page.get_by_text("مقرراتي المسجلة").wait_for(state="visible", timeout=10000)
            assert_no_horizontal_overflow(page, "student-overview-arabic-dark-rtl")
            snap(page, "17-student-arabic-rtl.png")

            page.get_by_role("button", name="التبديل للوضع الفاتح").click()
            assert page.locator("html").get_attribute("data-theme") == "light"
            page.wait_for_timeout(250)
            snap(page, "18-student-arabic-light.png")
            page.get_by_role("button", name="التبديل للوضع الداكن").click()
            page.get_by_role("button", name="تغيير اللغة").click()
            assert page.locator("html").get_attribute("dir") == "ltr"

            # Vertical escalation check in browser context: Student navigated to Admin route must be redirected
            page.goto(f"{BASE_URL}/app/admin/users", wait_until="domcontentloaded")
            page.wait_for_url("**/app/student/**", timeout=15000)

            # My Learning & Course Detail
            page.get_by_role("link", name="My learning", exact=True).click()
            page.wait_for_url("**/app/student/learning")
            page.locator("a[href*='/app/student/learning/']").first.wait_for(state="visible", timeout=15000)
            page.locator("a[href*='/app/student/learning/']").first.click()
            page.wait_for_url("**/app/student/learning/*")
            page.get_by_text("Credit Hours").wait_for(state="visible", timeout=15000)
            snap(page, "04-course-detail.png")

            # Resource Library + Light Theme Check
            page.get_by_role("link", name="Resource library", exact=True).click()
            page.wait_for_url("**/app/student/library")
            page.get_by_role("heading", name="Resource library").wait_for(state="visible", timeout=15000)
            page.get_by_role("button", name="Switch to light mode").click()
            assert page.locator("html").get_attribute("data-theme") == "light"
            page.wait_for_timeout(250)
            snap(page, "05-resource-library-light.png")
            page.get_by_role("button", name="Switch to dark mode").click()

            # Quizzes (Start Practice Quiz -> Answer -> Submit -> Result)
            page.get_by_role("link", name="Quizzes", exact=True).click()
            page.wait_for_url("**/app/student/quizzes")
            page.get_by_role("heading", name="Quizzes").wait_for(state="visible", timeout=15000)
            start_btn = page.get_by_role("button", name="Start attempt").first
            start_btn.wait_for(state="visible", timeout=10000)
            start_btn.click()
            page.wait_for_url("**/attempt", timeout=15000)
            page.locator("input[type='radio'], input[type='checkbox']").first.wait_for(state="visible", timeout=15000)
            page.locator("input[type='radio'], input[type='checkbox']").first.check()
            page.get_by_role("button", name="Submit Attempt").click()
            page.wait_for_url("**/attempts/**", timeout=15000)
            page.get_by_text("Score").first.wait_for(state="visible", timeout=15000)
            snap(page, "06-quiz-result.png")

            # Practical Work Submission using CodeMirror 6 Editor
            page.get_by_role("link", name="Practical work", exact=True).click()
            page.wait_for_url("**/app/student/practical")
            cm_content = page.locator("[data-testid='codemirror-wrapper'] .cm-content")
            cm_content.wait_for(state="visible", timeout=15000)
            cm_content.click()
            page.keyboard.press("Control+A")
            page.keyboard.type("function solve(n: number): number { return n * 2; } // CodeMirror E2E", delay=5)
            page.get_by_role("button", name="Submit work").click()
            page.wait_for_timeout(1500)
            snap(page, "07-practical-work-codemirror.png")

            # Subscription Management + Sandbox Flow if on Free plan
            page.goto(f"{BASE_URL}/app/student/subscription", wait_until="domcontentloaded")
            page.get_by_text("Current plan").wait_for(state="visible", timeout=15000)
            snap(page, "08-subscription-management.png")
            upgrade_btn = page.get_by_role("button", name="Upgrade plan")
            if upgrade_btn.count() > 0 and upgrade_btn.is_visible():
                upgrade_btn.click()
                page.get_by_role("button", name="Select Premium").click()
                page.get_by_role("button", name="Confirm Paid").click()
                page.wait_for_timeout(1500)
                receipt_btn = page.get_by_role("button", name="Receipt").first
                receipt_btn.wait_for(state="visible", timeout=10000)
                receipt_btn.click()
                page.get_by_text("Payment Receipt").wait_for(state="visible", timeout=10000)
                snap(page, "09-subscription-receipt.png")
                page.locator("button[aria-label='Close modal']").first.click()

            # Notifications, Achievements & Profile verification + Skip link check
            page.get_by_role("link", name="Achievements", exact=True).click()
            page.wait_for_url("**/app/student/achievements")
            page.get_by_role("heading", name="Achievements").wait_for(state="visible", timeout=15000)

            page.goto(f"{BASE_URL}/app/profile", wait_until="domcontentloaded")
            page.get_by_role("heading", name="Profile settings").wait_for(state="visible", timeout=15000)

            page.goto(f"{BASE_URL}/app/notifications", wait_until="domcontentloaded")
            page.get_by_role("heading", name="Notifications").wait_for(state="visible", timeout=15000)

            # Verify keyboard skip-to-content link focusability
            page.keyboard.press("Tab")
            skip_focused = page.evaluate("() => document.activeElement?.className?.includes('skip-link') ?? false")
            assert skip_focused, "Expected first Tab press to focus accessible skip-to-content link"

            # Multi-Viewport Responsive Check (Mobile 320-430, Tablet 768-1024, Desktop 1280-1920)
            page.goto(f"{BASE_URL}/app/student/overview", wait_until="domcontentloaded")
            page.get_by_text("Active learning tracks").wait_for(state="visible", timeout=15000)
            for width, height, tag in [
                (1920, 1080, "desktop-1920"),
                (1280, 800, "desktop-1280"),
                (1024, 768, "tablet-1024"),
                (768, 1024, "tablet-768"),
                (430, 932, "mobile-430"),
                (390, 844, "mobile-390"),
                (375, 812, "mobile-375"),
                (320, 640, "mobile-320"),
            ]:
                page.set_viewport_size({"width": width, "height": height})
                page.wait_for_timeout(150)
                assert_no_horizontal_overflow(page, f"student-overview-{tag}")
                if width == 390:
                    snap(page, "10-student-mobile.png")

            page.set_viewport_size({"width": 1440, "height": 900})
            sign_out(page)

            # 4. Instructor Full Flow
            sign_in(page, "instructor@iamready.local", "Instructor#12345")
            page.get_by_role("heading", name="Instructor Dashboard").wait_for(state="visible", timeout=15000)
            snap(page, "11-instructor-dashboard.png")

            for nav_label, url_part in [
                ("My courses", "/app/instructor/courses"),
                ("Question bank", "/app/instructor/questions"),
                ("Submissions", "/app/instructor/submissions"),
            ]:
                page.get_by_role("link", name=nav_label, exact=True).click()
                page.wait_for_url(f"**{url_part}")

            inspect_btn = page.get_by_role("button", name="Inspect & review").first
            inspect_btn.wait_for(state="visible", timeout=10000)
            inspect_btn.click()
            review_ta = page.get_by_role("dialog").locator("textarea")
            review_ta.wait_for(state="visible", timeout=10000)
            review_ta.fill("Clean complexity and edge-case handling. Approved in E2E.")
            page.get_by_role("dialog").get_by_role("button", name="Submit review").click()
            page.wait_for_timeout(1200)
            snap(page, "12-instructor-submissions.png")

            page.get_by_role("link", name="Reports", exact=True).click()
            page.wait_for_url("**/app/instructor/reports")
            page.get_by_role("heading", name="Instructor Reports").wait_for(state="visible", timeout=15000)
            sign_out(page)

            # 5. Admin Full Flow
            sign_in(page, "admin@iamready.local", "Admin#12345")
            page.get_by_role("heading", name="Platform Overview").wait_for(state="visible", timeout=15000)
            snap(page, "13-admin-dashboard.png")

            for nav_label, url_part in [
                ("Users & roles", "/app/admin/users"),
                ("Tracks & courses", "/app/admin/academics"),
                ("Approvals", "/app/admin/approvals"),
                ("Quizzes", "/app/admin/quizzes"),
                ("Plans & billing", "/app/admin/commercial"),
                ("Campaigns", "/app/admin/campaigns"),
                ("Reports", "/app/admin/reports"),
            ]:
                page.get_by_role("link", name=nav_label, exact=True).click()
                page.wait_for_url(f"**{url_part}")
                page.wait_for_timeout(450)
                if url_part == "/app/admin/users":
                    page.get_by_role("table").get_by_text("admin@iamready.local").wait_for(state="visible", timeout=10000)
                    snap(page, "15-admin-users.png")
                elif url_part == "/app/admin/campaigns":
                    page.get_by_role("heading", name="Track Advertisement Campaigns").wait_for(state="visible", timeout=10000)
                    snap(page, "16-admin-campaigns.png")

            page.get_by_role("heading", name="System Reports").wait_for(state="visible", timeout=15000)
            snap(page, "14-admin-reports.png")
            sign_out(page)
        except Exception:
            snap(page, "debug-failure.png")
            raise
        finally:
            browser.close()

    if console_errors:
        print("CONSOLE ERRORS:", console_errors)
    if page_errors:
        print("PAGE ERRORS:", page_errors)
    if server_5xx:
        print("SERVER 5XX:", server_5xx)

    assert not console_errors, f"Console errors occurred: {console_errors}"
    assert not page_errors, f"Uncaught page errors occurred: {page_errors}"
    assert not server_5xx, f"HTTP 5xx errors occurred: {server_5xx}"
    print("ALL PLAYWRIGHT E2E CHECKS PASSED CLEANLY!")


if __name__ == "__main__":
    main()
