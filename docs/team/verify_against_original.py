#!/usr/bin/env python3
"""Compare a project tree with the SHA-256 manifest of the ORIGINAL IAmReady source.
Usage:  python docs/team/verify_against_original.py [project_root]
Reports DELETED / MODIFIED / ADDED files. Exit code 1 if any original file is DELETED.
Ignored folders: node_modules, bin, obj, .vs, .git, dist.  Team docs (docs/team/*) and the three
personal root docs are reported as ADDED-DOCS (expected), not as problems."""
import hashlib, os, sys
root = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else ".")
manifest = os.path.join(root, "docs", "team", "ORIGINAL_MANIFEST.sha256")
orig = {}
for line in open(manifest, encoding="utf-8"):
    line = line.rstrip("\n")
    if line: h, p = line.split("  ", 1); orig[p] = h
SKIP = {"node_modules", "bin", "obj", ".vs", ".git", "dist"}
DOCS_ROOT = {"MEMBER_RESPONSIBILITIES.md", "PROJECT_FILE_OWNERSHIP.md", "GITHUB_WORKFLOW.md"}
cur = {}
for d, dirs, fs in os.walk(root):
    dirs[:] = [x for x in dirs if x not in SKIP]
    for f in fs:
        p = os.path.relpath(os.path.join(d, f), root).replace(os.sep, "/")
        h = hashlib.sha256(open(os.path.join(d, f), "rb").read()).hexdigest()
        cur[p] = h
# Two files of the original ZIP are matched by the original .gitignore (*.user, tsconfig.tsbuildinfo), so a Git
# checkout legitimately does not contain them. They are listed separately and are not counted as deletions.
GIT_IGNORED = {"backend/IAmReady.API/IAmReady.API.csproj.user", "frontend/iamready-web/tsconfig.tsbuildinfo"}
missing_ignored = sorted(p for p in orig if p not in cur and p in GIT_IGNORED)
deleted = sorted(p for p in orig if p not in cur and p not in GIT_IGNORED)
modified = sorted(p for p in orig if p in cur and cur[p] != orig[p])
added = sorted(p for p in cur if p not in orig)
docs = [p for p in added if p.startswith("docs/team/") or p in DOCS_ROOT]
added = [p for p in added if p not in docs]
print(f"original files: {len(orig)}  unchanged: {len(orig)-len(deleted)-len(modified)-len(missing_ignored)}")
print(f"absent but git-ignored by original .gitignore (expected in a Git checkout): {len(missing_ignored)}")
print(f"DELETED  ({len(deleted)}):"); [print("  -", p) for p in deleted]
print(f"MODIFIED ({len(modified)}):"); [print("  ~", p) for p in modified]
print(f"ADDED    ({len(added)}):"); [print("  +", p) for p in added]
print(f"ADDED-DOCS (team coordination docs, expected): {len(docs)}")
sys.exit(1 if deleted else 0)
