import argparse
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import sys
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parent.parent / "Bonkipelago"
REFERENCE_DIRS = {
    "MelonLoader": ("MelonLoader/net6", "MelonLoader/Il2CppAssemblies"),
    "BepInEx": ("BepInEx/core", "BepInEx/interop"),
}
REQUIRED_FILES = (
    "MelonLoader/net6/MelonLoader.dll",
    "MelonLoader/Il2CppAssemblies/Assembly-CSharp.dll",
    "BepInEx/core/BepInEx.Unity.IL2CPP.dll",
    "BepInEx/interop/Assembly-CSharp.dll",
)
VERSION_PATTERN = r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?"


def mod_version():
    version = ET.parse(ROOT / "Common.props").findtext("PropertyGroup/BonkipelagoVersion", "").strip()
    if not re.fullmatch(VERSION_PATTERN, version):
        raise ValueError("Format BonkipelagoVersion in Common.props like 1.2.3 or 1.2.3-beta.1")
    return version


def pack_references(args):
    games = {"MelonLoader": args.melon_game, "BepInEx": args.bepinex_game}
    files = {}
    for loader, directories in REFERENCE_DIRS.items():
        for directory in directories:
            source = games[loader] / directory
            dlls = sorted(source.glob("*.dll"))
            if not dlls:
                raise ValueError(f"No DLLs in {source}; install {loader} and launch that game installation once")
            for dll in dlls:
                files[f"{directory}/{dll.name}"] = dll
    for required in REQUIRED_FILES:
        if required not in files:
            raise ValueError(f"Missing required build reference: {required}")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(args.output, "x", zipfile.ZIP_DEFLATED) as bundle:
        for name, source in sorted(files.items()):
            bundle.write(source, name)
    print(f"Created {args.output} with {len(files)} reference DLLs")


def extract_references(bundle_path, destination):
    with zipfile.ZipFile(bundle_path) as bundle:
        members = bundle.infolist()
        names = set()
        for member in members:
            path = PurePosixPath(member.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in member.filename or ":" in member.filename:
                raise ValueError("Reference bundle contains an invalid path")
            if member.is_dir():
                continue
            if str(path.parent) not in sum(REFERENCE_DIRS.values(), ()) or path.suffix.lower() != ".dll":
                raise ValueError("Reference bundle must contain only DLLs in the expected loader directories")
            if member.filename in names:
                raise ValueError("Reference bundle contains duplicate files")
            names.add(member.filename)
        if not set(REQUIRED_FILES).issubset(names):
            raise ValueError("Reference bundle is missing the game or loader assemblies for one of the loaders")
        destination.mkdir(parents=True, exist_ok=True)
        for member in members:
            if member.is_dir():
                continue
            target = destination / member.filename
            target.parent.mkdir(parents=True, exist_ok=True)
            with bundle.open(member) as source, target.open("wb") as output:
                shutil.copyfileobj(source, output)


def fetch_references(args):
    url = os.environ.get("BONKIPELAGO_REFERENCES_URL", "")
    if not url:
        raise ValueError("Set the BONKIPELAGO_REFERENCES_URL repository Actions secret to the HTTPS URL of your reference ZIP; see README.md")
    if urllib.parse.urlsplit(url).scheme != "https":
        raise ValueError("BONKIPELAGO_REFERENCES_URL must use HTTPS")
    archive = args.destination.parent / "bonkipelago-references.zip"
    archive.parent.mkdir(parents=True, exist_ok=True)
    try:
        with urllib.request.urlopen(url, timeout=120) as source, archive.open("wb") as output:
            shutil.copyfileobj(source, output)
    except (urllib.error.URLError, TimeoutError):
        raise ValueError("Could not download the reference bundle; check BONKIPELAGO_REFERENCES_URL and its expiration") from None
    try:
        extract_references(archive, args.destination)
    finally:
        archive.unlink(missing_ok=True)
    print("Build references are ready")


def package_artifact(args):
    version = mod_version()
    source = ROOT / "build" / args.loader / args.configuration / "Bonkipelago.dll"
    if not source.is_file():
        raise ValueError(f"Build the {args.loader} {args.configuration} project before packaging")
    args.output.mkdir(parents=True, exist_ok=True)
    target = args.output / f"Bonkipelago-{args.loader}-{version}.dll"
    shutil.copy2(source, target)
    print(target)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("version", help="Print the version from Common.props")
    references = commands.add_parser("references", help="Package references from two prepared game installations")
    references.add_argument("--melon-game", type=Path, required=True)
    references.add_argument("--bepinex-game", type=Path, required=True)
    references.add_argument("--output", type=Path, default=ROOT / "build" / "ci-references.zip")
    fetch = commands.add_parser("fetch-references", help="Download the CI reference bundle from the repository secret URL")
    fetch.add_argument("--destination", type=Path, required=True)
    artifact = commands.add_parser("artifact", help="Copy a compiled DLL to a versioned artifact filename")
    artifact.add_argument("--loader", choices=REFERENCE_DIRS, required=True)
    artifact.add_argument("--configuration", default="Release")
    artifact.add_argument("--output", type=Path, default=ROOT / "build" / "artifacts")
    args = parser.parse_args()
    try:
        if args.command == "version":
            print(mod_version())
        elif args.command == "references":
            pack_references(args)
        elif args.command == "fetch-references":
            fetch_references(args)
        else:
            package_artifact(args)
    except (ValueError, OSError, ET.ParseError, zipfile.BadZipFile) as error:
        print(f"Error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())