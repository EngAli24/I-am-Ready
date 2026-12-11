import os
import shutil
import socket
import subprocess
import sys
import time
import urllib.request
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
API_DIR = ROOT / "backend" / "IAmReady.API"
INFRA_DIR = ROOT / "backend" / "IAmReady.Infrastructure"
SLN_PATH = ROOT / "backend" / "IAmReady.slnx"
WEB_DIR = ROOT / "frontend" / "iamready-web"


def require_tool(name: str, check_args: list[str]) -> str:
    resolved = shutil.which(name)
    if not resolved:
        raise RuntimeError(f"Required tool '{name}' was not found on PATH.")
    res = subprocess.run([resolved, *check_args], capture_output=True, text=True)
    if res.returncode != 0:
        raise RuntimeError(f"Tool check failed for '{name}': {res.stderr or res.stdout}")
    return resolved


def validate_environment():
    print("[E2E] Validating required toolchain...")
    dotnet = require_tool("dotnet", ["--version"])
    require_tool("node", ["--version"])
    npm_cmd = "npm.cmd" if os.name == "nt" else "npm"
    require_tool(npm_cmd, ["--version"])
    subprocess.run([sys.executable, "-c", "import playwright"], check=True)
    return dotnet, npm_cmd


def pick_free_port(preferred: int = 5189) -> int:
    for port in range(preferred, preferred + 50):
        try:
            with socket.create_connection(("localhost", port), timeout=0.3):
                continue
        except OSError:
            return port
    return preferred + 51


def wait_for_http(url: str, timeout: int = 90, proc: subprocess.Popen | None = None, name: str = "service"):
    deadline = time.time() + timeout
    while time.time() < deadline:
        if proc is not None and proc.poll() is not None:
            raise RuntimeError(f"{name} exited prematurely with code {proc.returncode}")
        try:
            with urllib.request.urlopen(url, timeout=2) as resp:
                if resp.status < 500:
                    return
        except Exception:
            time.sleep(0.5)
    raise RuntimeError(f"Timed out waiting for {name} at {url}")


def kill_tree(proc: subprocess.Popen | None):
    if proc is None:
        return
    try:
        if os.name == "nt":
            subprocess.run(["taskkill", "/F", "/T", "/PID", str(proc.pid)], capture_output=True)
        else:
            proc.terminate()
    except Exception:
        pass


def main():
    dotnet, npm_cmd = validate_environment()
    env = os.environ.copy()
    env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    env["ASPNETCORE_ENVIRONMENT"] = "Development"

    stamp = datetime.now().strftime("%Y%m%d-%H%M%S")
    screenshot_dir = Path(
        env.get("E2E_SCREENSHOT_DIR", str(ROOT / "tests" / "e2e" / "screenshots" / stamp))
    )
    screenshot_dir.mkdir(parents=True, exist_ok=True)
    env["E2E_SCREENSHOT_DIR"] = str(screenshot_dir)

    logs_dir = ROOT / "tests" / "e2e" / "logs"
    logs_dir.mkdir(parents=True, exist_ok=True)
    api_log = logs_dir / f"api-{stamp}.log"
    web_log = logs_dir / f"web-{stamp}.log"

    print("[E2E] Restoring and building .NET solution...")
    subprocess.run([dotnet, "restore", str(SLN_PATH)], cwd=str(ROOT), env=env, check=True)
    subprocess.run([dotnet, "build", str(SLN_PATH), "--no-restore"], cwd=str(ROOT), env=env, check=True)

    print("[E2E] Applying safe forward EF Core migrations to Development SQL Server...")
    ef_check = subprocess.run([dotnet, "ef", "--version"], capture_output=True, text=True)
    if ef_check.returncode == 0:
        subprocess.run(
            [
                dotnet,
                "ef",
                "database",
                "update",
                "--project",
                str(INFRA_DIR),
                "--startup-project",
                str(API_DIR),
                "--no-build",
            ],
            cwd=str(ROOT),
            env=env,
            check=True,
        )

    api_port = pick_free_port(5050)
    web_port = pick_free_port(5189)
    env["E2E_API_URL"] = f"http://localhost:{api_port}"
    env["E2E_BASE_URL"] = f"http://localhost:{web_port}"
    # Ensure Vite proxies /api to the dynamically allocated API port and API trusts Vite origin
    vite_proxy_target = f"http://localhost:{api_port}"
    env["VITE_API_PROXY_TARGET"] = vite_proxy_target
    env["Cors__AllowedOrigins__0"] = f"http://localhost:{web_port}"
    env["Cors__AllowedOrigins__1"] = f"http://127.0.0.1:{web_port}"

    api_f = open(api_log, "w", encoding="utf-8")
    web_f = open(web_log, "w", encoding="utf-8")

    api_proc = None
    web_proc = None
    try:
        api_proc = subprocess.Popen(
            [
                dotnet,
                "run",
                "--no-build",
                "--project",
                str(API_DIR / "IAmReady.API.csproj"),
                "--no-launch-profile",
                "--urls",
                f"http://localhost:{api_port}",
            ],
            cwd=str(API_DIR),
            env=env,
            stdout=api_f,
            stderr=subprocess.STDOUT,
        )
        wait_for_http(f"http://localhost:{api_port}/health", timeout=90, proc=api_proc, name="IAmReady.API")
        print(f"[E2E] API healthy on http://localhost:{api_port}")

        vite_bin = str(WEB_DIR / "node_modules" / ".bin" / ("vite.cmd" if os.name == "nt" else "vite"))
        web_proc = subprocess.Popen(
            [vite_bin, "--port", str(web_port), "--strictPort"],
            cwd=str(WEB_DIR),
            env=env,
            stdout=web_f,
            stderr=subprocess.STDOUT,
        )
        wait_for_http(f"http://localhost:{web_port}/login", timeout=45, proc=web_proc, name="Vite Dev Server")
        print(f"[E2E] Vite ready on http://localhost:{web_port}")

        res = subprocess.run([sys.executable, str(ROOT / "tests" / "e2e" / "verify_platform.py")], env=env)
        if res.returncode != 0:
            print("=== API LOG TAIL ===")
            api_f.flush()
            print(api_log.read_text(encoding="utf-8", errors="ignore")[-3000:])
            print("=== WEB LOG TAIL ===")
            web_f.flush()
            print(web_log.read_text(encoding="utf-8", errors="ignore")[-2000:])
        else:
            print(f"[E2E] Screenshots saved under: {screenshot_dir}")
            print(f"[E2E] Server logs saved under: {logs_dir}")
        sys.exit(res.returncode)
    except Exception as ex:
        print(f"[E2E ERROR] {ex}")
        api_f.flush()
        web_f.flush()
        if api_log.exists():
            print("=== API LOG ===")
            print(api_log.read_text(encoding="utf-8", errors="ignore")[-3000:])
        if web_log.exists():
            print("=== WEB LOG ===")
            print(web_log.read_text(encoding="utf-8", errors="ignore")[-2000:])
        sys.exit(1)
    finally:
        kill_tree(web_proc)
        kill_tree(api_proc)
        api_f.close()
        web_f.close()


if __name__ == "__main__":
    main()
