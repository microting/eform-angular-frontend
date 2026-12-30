#!/usr/bin/env python3
"""Fails when a repo still carries its old MIT licence, or depends on a package we may not use.

check_license.py [repo]         licence files, README, headers and package fields
check_license.py --deps [repo]  licences of all restored NuGet packages (run after `dotnet restore`)

The master copy lives in microting/microtingas, tools/license. Do not edit the copies in other repos.
"""
import json
import os
import re
import subprocess
import sys

REQUIRED = {
    "LICENSE": "# Microting Noncommercial License",
    "COMMERCIAL-LICENSE.md": "# Commercial license",
    "THIRD-PARTY-NOTICES.md": "# Third-party notices",
    "README.md": "](LICENSE)",
}
SOURCE = (".cs", ".ts", ".js", ".scss", ".css", ".html", ".sql", ".py", ".sh")
# eform-angular-frontend's check-login-path-fence.sh requires these to stay byte for byte unchanged, header included.
FROZEN = {
    "eFormAPI/eFormAPI.Web/Services/UserService.cs",
    "eFormAPI/eFormAPI.Web/Hosting/Security/ClaimsTransformer.cs",
}
MIT_TEXT = "Permission is hereby granted, free of charge"
COMMENT_BLOCK = re.compile(r"(?:/\*)?/\*(?:(?!\*/|/\*).)*\*/", re.S)
COPYRIGHT_LINE = re.compile(r"Copyright \(c\)[^\n]*", re.I)
PROJECT_IS_MIT = re.compile(r"(Project license:\**)[ \t]*MIT\b", re.I)
MIT_EXPRESSION = re.compile(r"<PackageLicenseExpression>\s*MIT\s*<", re.I)
STRONG_COPYLEFT = re.compile(r"(?<![A-Za-z])A?GPL", re.I)
BLOCKED_TEXT = re.compile(r"GNU (AFFERO )?GENERAL PUBLIC LICENSE|PolyForm Noncommercial", re.I)

OURS = ("microting.", "chemicalsbase")
# Packages we removed and do not want back: EPPlus is not free for commercial use, PureOtp is GPL-3.
BLOCKED_PACKAGES = {"epplus", "epplus.interfaces", "pureotp"}
# Older packages state a link or nothing instead of a licence name. These links are MIT, Apache, BSD or Microsoft terms.
KNOWN_URL = re.compile(
    r"^https?://(www\.)?(opensource\.org/licenses/(mit|apache|bsd|ms-pl)|apache\.org/licenses|nunit\.org/"
    r"|aws\.amazon\.com/apache2\.0|(go\.)?microsoft\.com/|aka\.ms/"
    r"|(raw\.)?github(usercontent)?\.com/(dotnet|aspnet|azure|azuread|microsoft|officedev|nunit)/)", re.I)
# Only Microsoft can publish under these names.
MICROSOFT = ("microsoft.", "system.", "netstandard.", "runtime.")
# Licence text read by hand on 2026-12-29: MIT, Apache-2.0, BSD or MS-PL. SharpZipLib is GPL with an exception for linking.
REVIEWED_PACKAGES = {
    "bouncycastle", "documentformat.openxml", "fare", "google.protobuf", "jmespath.net.parser", "k4os.compression.lz4",
    "messagepack", "moq", "netlegacysupport.action", "netlegacysupport.concurrentdictionary", "newtonsoft.json",
    "newtonsoft.json.bson", "openstack.netcoreswiftclient", "pclstorage", "pomelo.entityframeworkcore.mysql",
    "pomelo.jsonobject", "rabbitmq.client", "rebus", "rebus.castle.windsor", "rebus.mysql", "rebus.sqlserver", "restsharp",
    "sharpziplib", "sharpziplib.netstandard", "simmetrics.net", "sqlitepclraw.bundle_green", "sqlitepclraw.core",
    "sqlitepclraw.lib.e_sqlite3", "sqlitepclraw.lib.e_sqlite3.android", "sqlitepclraw.lib.e_sqlite3.linux",
    "sqlitepclraw.provider.e_sqlite3", "stackexchange.redis.strongname",
}


def read(path):
    with open(path, encoding="utf-8-sig", errors="replace", newline="") as f:
        return f.read()


def tracked_files(repo):
    out = subprocess.run(["git", "-C", repo, "ls-files", "-z"], capture_output=True, check=True).stdout
    names = [n for n in out.decode("utf-8", "surrogateescape").split("\0") if n]
    return [n for n in names if os.path.isfile(os.path.join(repo, n))]


def is_left_alone(name):
    return name in FROZEN or bool({"node_modules", "bin", "obj", ".yarn", "port"} & set(name.split("/")[:-1]))


def is_our_mit_block(block):
    """True for a comment block with the MIT licence, long or short, that names only Microting as owner."""
    owners = COPYRIGHT_LINE.findall(block)
    return ((MIT_TEXT in block or "The MIT License" in block)
            and bool(owners) and all("microting" in owner.lower() for owner in owners))


def check_repo(repo):
    problems = []
    for name, text in REQUIRED.items():
        path = os.path.join(repo, name)
        if not os.path.isfile(path):
            problems.append(f"{name}: missing")
        elif text not in read(path):
            problems.append(f"{name}: does not contain '{text}'")
    for name in tracked_files(repo):
        if is_left_alone(name):
            continue
        path, base = os.path.join(repo, name), os.path.basename(name)
        if base.lower().startswith("readme"):
            text = read(path)
            if MIT_TEXT in text or re.search(r"^The MIT License", text, re.M):
                problems.append(f"{name}: still has the MIT text")
        elif name.endswith(".md"):
            if PROJECT_IS_MIT.search(read(path)):
                problems.append(f"{name}: says the project is MIT")
        elif name.endswith((".csproj", ".props", ".targets", ".nuspec")):
            text = read(path)
            if MIT_EXPRESSION.search(text) or re.search(r'<license type="expression">\s*MIT', text, re.I):
                problems.append(f"{name}: package licence is still MIT")
        elif base == "package.json":
            if json.loads(read(path)).get("license") != "SEE LICENSE IN LICENSE":
                problems.append(f"{name}: licence field is not 'SEE LICENSE IN LICENSE'")
        elif name.endswith(SOURCE):
            if any(is_our_mit_block(block) for block in COMMENT_BLOCK.findall(read(path))):
                problems.append(f"{name}: still has our MIT header")
    return problems


def expression_is_blocked(expression):
    """A plain choice (OR) is fine as long as one of the alternatives is."""
    if not STRONG_COPYLEFT.search(expression):
        return False
    return " AND " in expression or all(STRONG_COPYLEFT.search(part) for part in expression.split(" OR "))


def nuspec_problem(nuspec_path, package_id):
    if package_id in BLOCKED_PACKAGES:
        return "package is on our blocked list"
    text = read(nuspec_path)
    licence = re.search(r'<license\s+type="(\w+)"[^>]*>(.*?)</license>', text, re.S | re.I)
    if licence and licence[1].lower() == "expression":
        return f"licence {licence[2].strip()}" if expression_is_blocked(licence[2]) else None
    if licence:
        path = os.path.join(os.path.dirname(nuspec_path), licence[2].strip().replace("\\", "/"))
        if not os.path.isfile(path):
            return f"licence file {licence[2].strip()} is not in the package"
        return "licence file we may not use" if BLOCKED_TEXT.search(read(path)[:2000]) else None
    url = re.search(r"<licenseUrl>\s*(.*?)\s*</licenseUrl>", text, re.S | re.I)
    if package_id in REVIEWED_PACKAGES or package_id.startswith(MICROSOFT) or (url and KNOWN_URL.search(url[1])):
        return None
    return f"licence not reviewed: {url[1] if url and url[1] else 'none stated'}"


def check_dependencies(repo):
    problems, seen = {}, set()
    for folder, dirs, files in os.walk(repo):
        dirs[:] = [d for d in dirs if d not in (".git", "node_modules", "bin")]
        if "project.assets.json" not in files:
            continue
        assets = json.loads(read(os.path.join(folder, "project.assets.json")))
        for key, library in assets.get("libraries", {}).items():
            package_id = key.split("/")[0].lower()
            # Our own older packages state no licence.
            if library.get("type") != "package" or key in seen or package_id.startswith(OURS):
                continue
            seen.add(key)
            spec = next((f for f in library.get("files", []) if f.endswith(".nuspec")), f"{package_id}.nuspec")
            paths = [os.path.join(root, library["path"], spec) for root in assets.get("packageFolders", {})]
            path = next((p for p in paths if os.path.isfile(p)), None)
            problem = nuspec_problem(path, package_id) if path else "package is not restored"
            if problem:
                problems[key] = problem
    if not seen:
        return ["no restored packages found: run dotnet restore first"]
    print(f"{len(seen)} packages checked")
    return [f"{key}: {problem}" for key, problem in sorted(problems.items())]


def main(args):
    check = check_dependencies if "--deps" in args else check_repo
    repo = next((a for a in args if not a.startswith("--")), ".")
    problems = check(repo)
    for problem in problems:
        print(problem)
    print("Licence check failed" if problems else "Licence check passed")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
