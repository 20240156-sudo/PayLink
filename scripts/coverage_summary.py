#!/usr/bin/env python3
"""Line coverage for domain logic (Domain/ and Application/ folders), from Cobertura XML.

Usage: python3 scripts/coverage_summary.py [min_percent]
Writes coverage-domain.md and appends it to $GITHUB_STEP_SUMMARY. Exit 1 if min_percent > 0 and not met.
"""
import glob, os, sys, xml.etree.ElementTree as ET

minimum = float(sys.argv[1]) if len(sys.argv) > 1 else float(os.environ.get("COVERAGE_MIN", "0"))
DOMAIN_MARKERS = ("/Domain/", "/Application/")
rows, tc, tv, ac, av = [], 0, 0, 0, 0
for path in sorted(glob.glob("**/TestResults/**/coverage.cobertura.xml", recursive=True)):
    root = ET.parse(path).getroot()
    c = v = 0
    for cls in root.iter("class"):
        name = "/" + cls.get("filename", "").replace("\\", "/")
        counted = any(m in name for m in DOMAIN_MARKERS)
        for line in cls.iter("line"):
            ac, av = ac + (line.get("hits") != "0"), av + 1
            if counted:
                v += 1
                c += line.get("hits") != "0"
    tc, tv = tc + c, tv + v
    rows.append(f"| {path.split('/')[0]} | {c}/{v} | {100 * c / max(v, 1):.1f}% |")
pct = 100 * tc / max(tv, 1)
out = ["## Domain-logic line coverage (Domain/ + Application/ folders, migrations excluded)", "",
       "| Test project | Lines | Coverage |", "|---|---|---|", *rows,
       f"| **Domain total** | {tc}/{tv} | **{pct:.1f}%** |", "",
       f"All measured code (for reference): {100 * ac / max(av, 1):.1f}%.",
       f"Threshold: {minimum:.0f}% ({'met' if pct >= minimum else 'NOT met'})."]
text = "\n".join(out)
print(text)
open("coverage-domain.md", "w").write(text)
if os.environ.get("GITHUB_STEP_SUMMARY"):
    open(os.environ["GITHUB_STEP_SUMMARY"], "a").write("\n" + text + "\n")
sys.exit(1 if minimum > 0 and pct < minimum else 0)
