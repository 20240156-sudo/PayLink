#!/usr/bin/env python3

import glob
import os
import sys
import xml.etree.ElementTree as ET

minimum = float(
    sys.argv[1] if len(sys.argv) > 1
    else os.environ.get("COVERAGE_MIN", "0")
)

reports = {}

for path in sorted(glob.glob(
    "**/TestResults/**/coverage.cobertura.xml",
    recursive=True
)):
    root = ET.parse(path).getroot()
    project = path.replace("\\", "/").split("/")[0]
    lines = {}

    for cls in root.iter("class"):
        filename = cls.get("filename", "").replace("\\", "/").lstrip("/")

        if filename.startswith("PayLink.Wallet/"):
            filename = filename[len("PayLink.Wallet/"):]

        parts = filename.split("/")

        if not any(part in ("Domain", "Application") for part in parts):
            continue

        for line in cls.iter("line"):
            key = (filename, line.get("number"))
            hit = int(line.get("hits", "0")) > 0
            lines[key] = lines.get(key, False) or hit

    reports[project] = lines

all_lines = {}
rows = []

for project, lines in sorted(reports.items()):
    covered = sum(lines.values())
    total = len(lines)

    rows.append(
        f"| {project} | {covered}/{total} | "
        f"{100 * covered / max(total, 1):.2f}% |"
    )

    for key, hit in lines.items():
        all_lines[key] = all_lines.get(key, False) or hit

covered = sum(all_lines.values())
total = len(all_lines)
pct = 100 * covered / max(total, 1)

out = [
    "## Domain and Application line coverage (unique source lines)",
    "",
    "| Test project | Covered / Total | Coverage |",
    "|---|---:|---:|",
    *rows,
    f"| **Unique total** | **{covered}/{total}** | **{pct:.2f}%** |",
    "",
    f"Threshold: {minimum:.0f}% "
    f"({'met' if pct >= minimum else 'NOT met'})."
]

report = "\n".join(out)
print(report)

with open("coverage-domain.md", "w", encoding="utf-8") as f:
    f.write(report + "\n")

summary = os.environ.get("GITHUB_STEP_SUMMARY")

if summary:
    with open(summary, "a", encoding="utf-8") as f:
        f.write("\n" + report + "\n")

sys.exit(1 if minimum > 0 and pct < minimum else 0)
