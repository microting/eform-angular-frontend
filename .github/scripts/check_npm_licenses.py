#!/usr/bin/env python3
"""Fails when an installed npm package has a licence we may not use, or none.

check_npm_licenses.py [folder with node_modules]   (run after `yarn install`)

The master copy lives in microting/microtingas, tools/license. Do not edit the copies in other repos.
"""
import json
import os
import re
import sys

from check_license import expression_is_blocked

FREE = re.compile(r"\b(MIT|ISC|Apache|BSD|0BSD|BlueOak|CC0|CC-BY-[34]|Unlicense\b|Python-2\.0|Artistic-2\.0|Zlib|MPL-2\.0|WTFPL)", re.I)
# Licence file read by hand on 2026-12-30: MIT, but package.json does not say so.
REVIEWED_PACKAGES = {"run"}


def licence_of(package):
    licence = package.get("license") or package.get("licenses") or ""
    entries = licence if isinstance(licence, list) else [licence]
    return " OR ".join(e.get("type", "") if isinstance(e, dict) else str(e) for e in entries)


def packages(folder):
    for root, dirs, files in os.walk(folder):
        parent = os.path.dirname(root)
        if os.path.basename(parent).startswith("@"):
            parent = os.path.dirname(parent)
        if "package.json" in files and os.path.basename(parent) == "node_modules":
            with open(os.path.join(root, "package.json"), encoding="utf-8-sig") as f:
                yield json.load(f)


def check(folder):
    problems, seen = set(), 0
    for package in packages(folder):
        seen += 1
        name, licence = package.get("name", "?"), licence_of(package)
        label = f"{name}@{package.get('version', '?')}"
        if expression_is_blocked(licence):
            problems.add(f"{label}: licence {licence}")
        elif name not in REVIEWED_PACKAGES and not FREE.search(licence):
            problems.add(f"{label}: licence not reviewed: {licence or 'none stated'}")
    if not seen:
        return ["no installed npm packages found: run yarn install first"]
    print(f"{seen} npm packages checked")
    return sorted(problems)


if __name__ == "__main__":
    found = check(sys.argv[1] if len(sys.argv) > 1 else ".")
    print("\n".join(found + ["Licence check failed" if found else "Licence check passed"]))
    sys.exit(1 if found else 0)
