"""package-mac.py <rcodesign> <folder> : builds "Discord Glass.app" for both kinds of Mac and writes one zip each into the folder.

Works on any system. The signature is ad hoc: Apple silicon refuses programs without one, and macOS calls an app with a
broken one damaged. It does not replace Apple's notarization, so macOS still asks before the first start of a download.
"""
import json
import plistlib
import shutil
import subprocess
import sys
import tempfile
import zipfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "src" / "DiscordGlass.Mac"
APP = "Discord Glass.app"
PROGRAM = "DiscordGlass"
CPUS = ("arm64", "x64")
MODE_FILE, MODE_PROGRAM = 0o100644 << 16, 0o100755 << 16
UNIX = 3
MACH_O = (b"\xcf\xfa\xed\xfe", b"\xca\xfe\xba\xbe")

version = json.loads((ROOT / "project.json").read_text("utf-8"))["version"]
INFO = {
    "CFBundleDevelopmentRegion": "en",
    "CFBundleDisplayName": "Discord Glass",
    "CFBundleExecutable": PROGRAM,
    "CFBundleIconFile": "app.icns",
    "CFBundleIdentifier": "io.github.everylunchroo.discord-glass",
    "CFBundleInfoDictionaryVersion": "6.0",
    "CFBundleName": "Discord Glass",
    "CFBundlePackageType": "APPL",
    "CFBundleShortVersionString": version,
    "CFBundleVersion": version,
    "LSApplicationCategoryType": "public.app-category.utilities",
    "LSMinimumSystemVersion": "12.0",
    "NSHighResolutionCapable": True,
    "NSHumanReadableCopyright": "MIT License",
    "NSPrincipalClass": "NSApplication",
}


def run(*command):
    done = subprocess.run([str(c) for c in command], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        sys.exit(f"{command[0]} failed:\n{done.stdout}{done.stderr}")


def is_program(file):
    with file.open("rb") as stream:
        return stream.read(4) in MACH_O


def package(cpu, rcodesign, out, work):
    contents = work / cpu / APP / "Contents"
    run("dotnet", "publish", SOURCE, "-c", "Release", "-r", f"osx-{cpu}", "--no-restore", "--nologo", "-o", contents / "MacOS")
    strangers = [f.name for f in (contents / "MacOS").iterdir() if not is_program(f)]
    if strangers:
        sys.exit(f"Not a program, so it would break the signature: {strangers}")
    (contents / "Resources").mkdir()
    shutil.copy(SOURCE / "app.icns", contents / "Resources")
    (contents / "Info.plist").write_bytes(plistlib.dumps(INFO))
    run(rcodesign, "sign", contents.parent)

    target = out / f"DiscordGlass-mac-{cpu}.zip"
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for file in sorted(f for f in contents.rglob("*") if f.is_file()):
            entry = zipfile.ZipInfo(file.relative_to(work / cpu).as_posix(), (1980, 1, 1, 0, 0, 0))
            entry.create_system = UNIX  # otherwise macOS ignores the modes, and the program is not a program
            entry.external_attr = MODE_PROGRAM if is_program(file) else MODE_FILE
            entry.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(entry, file.read_bytes(), compresslevel=9)
    return target


def main():
    if len(sys.argv) != 3:
        sys.exit("Usage: python scripts/package-mac.py <rcodesign> <folder>")
    rcodesign, out = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()
    out.mkdir(parents=True, exist_ok=True)
    run("dotnet", "restore", SOURCE)
    with tempfile.TemporaryDirectory() as work, ThreadPoolExecutor() as pool:
        for target in pool.map(lambda cpu: package(cpu, rcodesign, out, Path(work)), CPUS):
            print(f"{target.name} {target.stat().st_size // 1024 // 1024} MB")


if __name__ == "__main__":
    main()
