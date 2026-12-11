#!/usr/bin/env python3
"""Integration helper: compare the five feature branches with the original baseline.
Run from the repository root:   python docs/team/branch_overlap_report.py [base_ref]
base_ref defaults to the tag 'original-baseline' (the untouched original project).
For every branch it lists Added / Modified / Deleted files, then:
  * OVERLAP      - files changed by two or more branches (merge needs care)
  * OUT-OF-SCOPE - files a member changed although the ownership matrix does not give them
                   that file (exclusive file of someone else, foundation/locked file, ...)
  * DELETED      - any deletion of an original file (should be empty)
Read-only: it never changes the repository."""
import csv, subprocess, sys, os
base = sys.argv[1] if len(sys.argv) > 1 else "original-baseline"
BR = {"Ali": "feature/ali-auth-business", "Basmala": "feature/basmala-academic", "Sama": "feature/sama-learning-materials",
      "Noura": "feature/noura-quiz", "Sameh": "feature/sameh-programming"}
def git(*a): return subprocess.run(["git", *a], capture_output=True, text=True, check=True).stdout
matrix = {}
with open(os.path.join("docs", "team", "OWNERSHIP_MATRIX.csv"), newline="", encoding="utf-8") as f:
    for r in csv.DictReader(f): matrix[r["path"]] = r
changes = {}
for m, b in BR.items():
    try: out = git("diff", "--name-status", "--no-renames", f"{base}...{b}")
    except subprocess.CalledProcessError: print(f"!! branch {b} not found"); continue
    changes[m] = {}
    for line in out.splitlines():
        st, p = line.split("\t", 1)
        if p.startswith("docs/team/"): continue
        changes[m][p] = st
for m, ch in changes.items():
    print(f"\n== {m} ({BR[m]}): {len(ch)} files  A={sum(v=='A' for v in ch.values())} M={sum(v=='M' for v in ch.values())} D={sum(v=='D' for v in ch.values())}")
paths = {}
for m, ch in changes.items():
    for p in ch: paths.setdefault(p, []).append(m)
print("\n== OVERLAP (changed by 2+ branches)")
ov = {p: ms for p, ms in paths.items() if len(ms) > 1}
for p, ms in sorted(ov.items()):
    cat = matrix.get(p, {}).get("category", "NEW-FILE")
    print(f"  {p}  <- {', '.join(ms)}   [{cat}]")
if not ov: print("  none")
print("\n== OUT-OF-SCOPE (member changed a file the matrix does not give them)")
n = 0
for m, ch in changes.items():
    for p in ch:
        r = matrix.get(p)
        if r is None: continue            # new files are reviewed manually
        allowed = r["primary_owner"] == m or (r["category"] == "SHARED" and (m in r["co_owners_or_dependents"].split(";") or m in r["regions"]))
        if not allowed: print(f"  {m}: {p}  [{r['category']}, owner {r['primary_owner']}]"); n += 1
if not n: print("  none")
print("\n== DELETED original files")
d = [(m, p) for m, ch in changes.items() for p, st in ch.items() if st == "D"]
for m, p in d: print(f"  {m}: {p}")
if not d: print("  none")
sys.exit(1 if d else 0)
