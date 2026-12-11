# docs/team

Coordination documents added to the original IAmReady project for the five-member split. They are identical in all five ZIPs and committed to Git, so they never conflict.

* `TEAM_RESPONSIBILITIES.md` - the five members' responsibilities and where they live in the code
* `PROJECT_FILE_OWNERSHIP.md` / `OWNERSHIP_MATRIX.csv` - ownership of every original file (with SHA-256 of the original)
* `ORIGINAL_MANIFEST.sha256` + `verify_against_original.py` - report modified / added / deleted files versus the original (`python docs/team/verify_against_original.py .`)
* `branch_overlap_report.py` - compares the five feature branches with tag `original-baseline`, shows overlaps, out-of-scope edits and deletions (`python docs/team/branch_overlap_report.py`)
