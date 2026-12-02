"""Verify a tagged checkout and its NuGet package before publication."""
import re
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

BASE = "W.EntityFrameworkCore.Dameng"
EF = "Microsoft.EntityFrameworkCore.Relational"


def commit(ref):
    return subprocess.check_output(["git", "rev-parse", ref], text=True).strip()


def base_version():
    project = ElementTree.parse(f"src/{BASE}/{BASE}.csproj")
    version = project.findtext(".//VersionPrefix")
    suffix = project.findtext(".//VersionSuffix")
    return f"{version}-{suffix}" if suffix else version


def verify(tag, directory):
    match = re.fullmatch(r"(wdriver-)?v((10|11)\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)", tag)
    if not match:
        sys.exit(f"Unsupported release tag: {tag}")
    extension, version, major = match.groups()
    branch = "main" if major == "10" else "release/ef11"
    if commit("HEAD") != commit(f"refs/tags/{tag}^{{commit}}"):
        sys.exit("Checkout does not match the release tag")
    subprocess.run(["git", "merge-base", "--is-ancestor", "HEAD", f"origin/{branch}"], check=True)

    package = BASE + ".WDriver" if extension else BASE
    files = list(Path(directory).glob("*.nupkg"))
    if len(files) != 1:
        sys.exit("Expected exactly one NuGet package")
    with ZipFile(files[0]) as archive:
        metadata = ElementTree.fromstring(archive.read(f"{package}.nuspec")).find("{*}metadata")
        if metadata.findtext("{*}id") != package or metadata.findtext("{*}version") != version:
            sys.exit("Package identity does not match tag")
        tfm = f"net{major}.0"
        groups = metadata.findall("{*}dependencies/{*}group")
        if len(groups) != 1 or groups[0].get("targetFramework") != tfm:
            sys.exit(f"Expected a single {tfm} dependency group")
        if f"lib/{tfm}/{package}.dll" not in archive.namelist():
            sys.exit(f"Missing {tfm} library")
        deps = {item.get("id"): item.get("version").replace(" ", "") for item in groups[0]}

    if extension:
        paired = base_version()
        if paired.split(".")[0] != major or deps.get(BASE) != f"[{paired}]":
            sys.exit("Extension must reference the exact base version from this checkout")
    else:
        packages = ElementTree.parse("Directory.Packages.props")
        expected = packages.find(f".//PackageVersion[@Include='{EF}']").get("Version")
        if not re.fullmatch(rf"\[{major}\.\d+\.\d+,{int(major) + 1}\.0\.0\)", expected):
            sys.exit("EF dependency must be bounded to the tagged major version")
        if deps.get(EF) != expected:
            sys.exit("Packed EF dependency differs from Directory.Packages.props")


if __name__ == "__main__":
    verify(*sys.argv[1:])
