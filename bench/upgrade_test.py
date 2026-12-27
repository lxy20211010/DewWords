"""Check packaging policy and overlay a built package on earlier local releases."""
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

project = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(project))
sys.dont_write_bytecode = True
from package import check_manifest, check_paths, shared
from lexicon.word_index import pack, records

# Exercise both index versions at the byte boundary, including empty IPA values.
for size, header in [(255, b"DWI2"), (256, b"DWI1")]:
    sample = [("a", ""), ("b", "ɑ"+"x"*(size-4))]
    raw = pack(b"DWI", sample)
    assert raw[:4] == header
    assert [(k.decode("ascii"), v.decode("utf8")) for k,v in records(raw, b"DWI")] == sample
    for invalid in (raw[:-1], raw[:4]+bytes(4)+raw[8:], raw[:8]+b"\1"+raw[9:]):
        try:
            list(records(invalid, b"DWI"))
        except ValueError:
            continue
        raise AssertionError("Damaged index accepted")

manifest = json.loads((project / "src/manifest.json").read_text("utf8"))
version = manifest["Version"]
for keys in [["GitHub:test-owner/DewWords"], ["Nexus:123"], ["Nexus:123", "GitHub:test-owner/DewWords"]]:
    assert check_manifest(dict(manifest, UpdateKeys=keys), True) == version
def reject(public=True, **changes):
    try:
        check_manifest({**manifest, **changes}, public)
    except ValueError:
        return
    raise AssertionError(changes)

for keys in [[], ["Nexus:0"], ["GitHub:owner"], ["GitHub:owner/.."], ["GitHub:owner/name/extra"],
             ["https://github.com/owner/name"], ["Nexus:1", "Nexus:1"], [None], "Nexus:1"]:
    reject(UpdateKeys=keys)
for field in ("UniqueID", "EntryDll", "Version"):
    reject(False, **{field: "changed"})

for names in [["assets/ipa.bin", "Assets/IPA.bin"], ["é", "e\u0301"], [r"assets\type.bin"], ["/bin"], ["../bin"]]:
    try:
        check_paths(names)
    except ValueError:
        continue
    raise AssertionError(names)

out = project.parent / "outputs"
build = Path(sys.argv[1]) if len(sys.argv) > 1 else out / "local"
assert "licenses/CMUdict.txt" in shared
assert {p.name for p in (project / "src/assets").iterdir() if p.suffix in {".bin", ".png", ".tsv"}} == {
    Path(name).name for name in shared if name.startswith("assets/")
}
for mode, folder in [("Mod", "DewWords/"), ("源码", f"DewWords-{version}/src/")]:
    with ZipFile(build / f"DewWords-{version}-{mode}.zip") as archive:
        check_paths(archive.namelist())
        if mode == "Mod":
            assert set(archive.namelist()) == {folder + name for name in [*shared, manifest["EntryDll"]]}
        assert json.loads(archive.read(folder+"manifest.json")) == manifest
        if mode == "源码":
            assert f"DewWords-{version}/lexicon/word_index.py" in archive.namelist()
        for asset in shared:
            assert archive.read(folder+asset) == (project / "src" / asset).read_bytes()
        for name in archive.namelist():
            assert Path(name).name.lower() not in ("config.json", "settings.json")
            assert not Path(name).name.lower().startswith(("record-", "favorites-"))

custom = {"SpeechVolume": 0, "ReadKey": "F2", "VoiceEnabled": False, "LookupHint": False}
count = 0
with ZipFile(build / f"DewWords-{version}-Mod.zip") as new:
    for previous in sorted({*out.glob("DewWords-*-Mod.zip"), *build.glob("DewWords-*-Mod.zip")}):
        if previous.name == Path(new.filename).name:
            continue
        with TemporaryDirectory() as root, ZipFile(previous) as old:
            old.extractall(root)
            config = Path(root) / "DewWords/config.json"
            prefs = json.loads(config.read_text("utf8")) if config.exists() else {}
            original = json.dumps({**prefs, **custom}, indent=2).encode()
            config.write_bytes(original)
            new.extractall(root)
            assert config.read_bytes() == original
            assert json.loads((config.parent/"manifest.json").read_bytes()) == manifest
            assert (config.parent/"DewWords.dll").read_bytes() == new.read("DewWords/DewWords.dll")
            count += 1
print(f"Release checks and both archives OK. Overlay tests with preserved settings: {count}.")
