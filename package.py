"""Build the runtime and source ZIPs from explicit allowlists. Never include the raw game catalog."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
from unicodedata import normalize
from zipfile import ZipFile, ZIP_DEFLATED

project = Path(__file__).resolve().parent
src = project / "src"


def check_manifest(manifest, public):
    if manifest.get("UniqueID") != "DewWords.ValleyEnglish" or manifest.get("EntryDll") != "DewWords.dll":
        raise ValueError("Keep the original mod ID and DLL name to preserve player data.")
    version = manifest.get("Version", "")
    if not isinstance(version, str) or not re.fullmatch(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}", version):
        raise ValueError("Expected a stable major.minor.patch version.")
    keys = manifest.get("UpdateKeys")
    if not isinstance(keys, list) or (public and not keys):
        raise ValueError("Add a real GitHub or Nexus source to src/manifest.json UpdateKeys before release.")
    seen = set()
    for key in keys:
        if not isinstance(key, str) or not re.fullmatch(
                r"Nexus:[1-9][0-9]*|GitHub:[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*/[a-zA-Z0-9_.-]+", key):
            raise ValueError("Expected Nexus:<number> or GitHub:<owner>/<repo>.")
        if key.lower() in seen or key.endswith(("/.", "/..")):
            raise ValueError("Invalid or duplicate update source.")
        seen.add(key.lower())
    return version


def check_dll(dll, version):
    if not dll.is_file() or dll.name != "DewWords.dll":
        raise ValueError("Expected a compiled DewWords.dll.")
    if os.name == "nt":
        # Read the Windows version resource without loading the player's game or the mod.
        import ctypes as c
        api = c.windll.version
        data = c.create_string_buffer(api.GetFileVersionInfoSizeW(str(dll), None))
        value, size = c.c_wchar_p(), c.c_uint()
        if (not api.GetFileVersionInfoW(str(dll), 0, len(data), data)
            or not api.VerQueryValueW(data, r"\StringFileInfo\000004b0\FileVersion", c.byref(value), c.byref(size))
            or value.value != version + ".0"):
            raise ValueError("DLL file version does not match manifest.json. Rebuild before packaging.")
    else:
        # Roslyn writes the same UTF-16 VERSIONINFO resource on macOS. Values start at a DWORD boundary.
        data = dll.read_bytes()
        field = "FileVersion\0".encode("utf-16-le")
        offset = data.rfind(field)
        start = (offset + len(field) + 3) & ~3
        if not data.startswith(b"MZ") or offset < 0 or not data.startswith((version + ".0\0").encode("utf-16-le"), start):
            raise ValueError("DLL file version does not match manifest.json. Rebuild before packaging.")


def check_paths(names):
    # Finder and Windows can merge entries that differ only in case or Unicode normalization.
    seen = set()
    for name in names:
        key = normalize("NFD", name).casefold()
        if key in seen or "\\" in name or ":" in name or any(part in ("", ".", "..") for part in name.split("/")):
            raise ValueError(f"Conflicting or non-portable ZIP path: {name}")
        seen.add(key)


shared = ["manifest.json","说明.txt","assets/lex.bin","assets/extra.bin","assets/ipa.bin","assets/context.bin","assets/type.bin","assets/gramophone.png","assets/manual.png"]
shared.append("assets/sve.tsv")
shared.extend("licenses/" + p.name for p in sorted((src/"licenses").glob("*.txt")))
tools = ["README.md","AGENTS.md","开发与验证.md","scan.cs","lexscan.cs","glyphs.cs","validate.cs",
         "preview.cjs","preview-template.html","check_html.cjs","package.py","bench/upgrade_test.py"]
tools.extend("bench/" + p.name for p in sorted((project/"bench").glob("*.cs")))
tools.extend([".gitignore","design/gramophone/gramophone.psd","design/gramophone/gramophone.png"])
tools.extend("docs/" + name for name in ("guide.md","release.md","ui-guidelines.md","controls.pdf","lookup.png","record.png","manual.png","settings.png","bindings.png","hints.png"))
tools.extend("lexicon/" + p for p in ("build.py","pronunciation.py","word_index.py","extension.py","extra-words.txt","mod-words.txt","ipa.tsv","export.ps1","coverage.tsv","dialogue.tsv","evidence.tsv",
                                     "phrases.tsv","neighbors.tsv","words.txt"))
source = shared + sorted(p.name for p in src.glob("*.cs")) + [
    "DewWords.csproj","core.txt","extra-glyphs.txt","ipa-glyphs.txt","han-glyphs.txt","prepare.py"]


def build(dll, public):
    manifest = json.loads((src / "manifest.json").read_text("utf8"))
    version = check_manifest(manifest, public)
    if f'AssemblyVersion("{version}.0")' not in (src/"Version.cs").read_text("utf8"):
        raise ValueError("Version.cs does not match manifest.json.")
    check_dll(dll, version)
    dest = project.parent / "outputs"
    if not public:
        dest /= "local"
    dest.mkdir(parents=True, exist_ok=True)
    print("Release" if public else "Local test only", version, manifest["UpdateKeys"])
    for mode in ("Mod","源码"):
        final = dest / f"DewWords-{version}-{mode}.zip"
        if mode == "Mod":
            prefix = "DewWords/"
            files = {name:src/name for name in shared}
            files["DewWords.dll"] = dll
        else:
            prefix = f"DewWords-{version}/"
            files = {name:project/name for name in tools}
            files.update({"src/"+name:src/name for name in source})
        if any(path.name.lower() in ("config.json", "settings.json") or path.name.lower().startswith(("record-", "favorites-"))
               for path in files.values()):
            raise ValueError("Player data must never be distributed.")
        if mode == "Mod" and len(files) != len(shared)+1:
            raise ValueError("Unexpected mod file count.")
        if mode == "源码" and any(k.lower().endswith((".dll",".exe",".wav")) for k in files):
            raise ValueError("Unexpected binary in source archive.")
        if any(not f.is_file() for f in files.values()):
            raise FileNotFoundError([str(f) for f in files.values() if not f.is_file()])
        check_paths(files)
        with ZipFile(final,"w",compression=ZIP_DEFLATED,compresslevel=9) as z:
            for name, path in files.items():
                z.write(path, prefix+name)
        with ZipFile(final) as z:
            if z.testzip() or len(z.namelist()) != len(files) or any(
                    z.read(prefix+name) != path.read_bytes() for name, path in files.items()):
                raise ValueError(f"Archive verification failed: {final.name}")
        print(final.name,final.stat().st_size,len(files),hashlib.sha256(final.read_bytes()).hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group(required=True)
    modes.add_argument("--local", action="store_true", help="write local test archives to outputs/local")
    modes.add_argument("--release", action="store_true", help="require update sources before packaging")
    parser.add_argument("dll", type=Path, nargs="?", default=src/"DewWords.dll")
    args = parser.parse_args()
    try:
        build(args.dll, args.release)
    except ValueError as error:
        parser.error(str(error))
