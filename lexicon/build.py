"""Compile local bilingual resources + authored rules. Never ship the game's sentences."""
import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import struct

HERE = Path(__file__).resolve().parent
WORD = r"[a-z]+(?:[-'][a-z]+)*"
TARGET = re.compile(WORD + r"(?: " + WORD + r"){0,3}")
SEPARATOR = re.compile(r"[#|^¦]")
CONTROL = re.compile(r"\$(?:[hslauk]|\d+)|\[\d[\d ]*\]|%noturn|%fork")
NO = "-"


def read_table(name, columns):
    seen = set()
    for line, row in enumerate((HERE / (name + ".tsv")).read_text("utf-8-sig").splitlines(), 1):
        if not row or row.startswith("#"):
            continue
        fields = row.split("\t")
        identity = tuple(fields[:columns-4])
        if len(fields) != columns or identity in seen or any(not f or f != f.strip() for f in fields):
            raise ValueError(f"{name}:{line} duplicate, missing or malformed fields: {fields}")
        seen.add(identity)
        if not TARGET.fullmatch(fields[0 if name=="evidence" else -5]):
            raise ValueError(f"{name}:{line} invalid expression")
        if any(len(text) > limit for text, limit in zip(fields[-3:], (14, 10, 18))):
            raise ValueError(f"{name}:{line} too long for the bubble")
        yield tuple(fields)


def signature(text):
    # Same FNV-1a over UTF-16 code units as ContextIndex.Signature.
    value = 14695981039346656037
    for (unit,) in struct.iter_unpack("<H", text.encode("utf-16-le")):
        value = ((value ^ unit) * 1099511628211) & 0xffffffffffffffff
    return value


def segments(text):
    parts = SEPARATOR.split(text or "")
    for i, part in enumerate(parts):
        if part.startswith("$") or (i and parts[i-1].startswith("$r ")):
            yield ""
            continue
        yield CONTROL.sub("", part).strip().rstrip("{").rstrip()


def encode(text):
    # BinaryReader.ReadString uses a 7-bit byte count.
    raw = ("" if text == NO else text).encode()
    size = len(raw)
    if size >= 16384:
        raise ValueError("Unexpected long field")
    return (bytes([size]) if size < 128 else bytes([128 | (size & 127), size >> 7])) + raw


def compile_data(catalog, out, tests):
    exact, clues = defaultdict(list), defaultdict(list)
    for npc, key, *entry in read_table("dialogue", 7):
        exact[npc, key].append(tuple(entry))
    for word, pattern, *gloss in read_table("evidence", 6):
        clues[word].append((re.compile(pattern), (word, *gloss)))
    general = [(*row, NO, NO) for row in read_table("phrases", 5)]
    general += [(*row, left, right) for left, right, *row in read_table("neighbors", 7)]
    # More specific/longer rules win. The game only visits the matching first-word bucket.
    def priority(row):
        return -row[0].count(" "), row[-2:].count(NO)
    general.sort(key=priority)
    targets = {rule[0] for rule in general if rule[-2:]==(NO,NO)}
    index, audit, counters, matched, examples = {}, defaultdict(Counter), Counter(), set(), []
    rows = json.loads(catalog.read_text("utf-8-sig"))
    ids = {(x["npc"],x["key"]) for x in rows}
    if len(rows)!=len(ids) or not ids or exact.keys()-ids:
        raise ValueError(f"Check local game version and keys: {exact.keys()-ids}")

    for row in sorted(rows, key=lambda r:(r["npc"],r["key"])):
        npc, key = row["npc"], row["key"]
        asset = "Characters\\Dialogue\\" + npc + ":" + key
        english, chinese = list(segments(row["en"])), list(segments(row["zh"]))
        aligned = len(english)==len(chinese) and SEPARATOR.findall(row["en"])==SEPARATOR.findall(row["zh"] or "")
        stat = audit[npc]
        stat["records"] += 1
        stat["zh"] += bool(row["zh"])
        flags = set()
        custom = {entry[0]:entry for entry in exact.get((npc,key),())}
        for pos, line in enumerate(english):
            if not line:
                continue
            low = line.lower().replace("’","'").replace("‘","'")
            possible = defaultdict(list)
            words = list(re.finditer(WORD,low))
            for i, first in enumerate(words):
                for last in words[i:i+4]:
                    span = (first.start(), last.end())
                    phrase = low[slice(*span)]
                    if phrase in targets or phrase in custom or phrase in clues:
                        possible[phrase].append(span)
            common = [span for word, ranges in possible.items() if word in targets for span in ranges]
            if common:
                flags.add("phrases")
            # Exact annotations are reviewed per resource key. Parallel translations
            # can only supply additional senses for unique, unambiguous matches.
            occupied, selected = [], []
            for word, entry in custom.items():
                if word not in possible:
                    continue
                matched.add((npc,key,word))
                occupied.extend(possible[word])
                selected.append(("authored",entry))
            if aligned:
                for word, ranges in possible.items():
                    if word not in clues or len(ranges)!=1:
                        continue
                    a,b = ranges[0]
                    if any(a<y and x<b for x,y in occupied+common):
                        continue
                    choices = [entry for regex,entry in clues[word] if regex.search(chinese[pos])]
                    if len(choices)==1:
                        occupied.append((a,b))
                        selected.append(("aligned",choices[0]))
            if not selected:
                if tests:
                    examples.append([asset,line,[]])
                continue
            # Unresolved substitutions could address another character/item. Leave those
            # to ordinary lookup, never force an exact match against a different sentence.
            if any(c in line for c in "%$[]{}"):
                counters["dynamic_skipped"] += len(selected)
                continue
            code = signature(line)
            for source,entry in selected:
                k = asset,code,entry[0]
                if k in index and index[k]!=entry:
                    raise ValueError(f"Ambiguous assignment {k}")
                if k not in index:
                    flags.add(source)
                    counters[source] += 1
                    index[k] = entry
            if tests:
                examples.append([asset,line,[entry[0] for _,entry in selected]])
        for flag in flags:
            stat[flag] += 1
        stat["special"] += bool(flags & {"authored","aligned"})
        stat["indexed"] += bool(flags)

    unbound={(n,k,r[0]) for (n,k),group in exact.items() for r in group}-matched
    if unbound:
        print("Unsupported control/response entries:", sorted(unbound))
    binary=bytearray(struct.pack("<4sI",b"DWC1",len(general)+len(index)))
    for entry in general:
        binary += encode(NO) + b"".join(map(encode,entry))
    for (asset,code,_),entry in sorted(index.items()):
        binary += encode(asset) + struct.pack("<Q",code) + b"".join(map(encode,(*entry,NO,NO)))
    out.write_bytes(binary)
    if tests:
        tests.write_text(json.dumps(examples,ensure_ascii=False),encoding="utf8")
    columns = ("records","zh","authored","aligned","special","phrases","indexed")
    totals = sum(audit.values(),Counter())
    with (HERE/"coverage.tsv").open("w",encoding="utf8",newline="\n") as log:
        print("sheet",*columns,sep="\t",file=log)
        for name, stat in [*sorted(audit.items()),("TOTAL",totals)]:
            print(name,*(stat[c] for c in columns),sep="\t",file=log)
    print(len(audit),"sheets",dict(totals))
    print("General rules",len(general),"scoped",dict(counters),"compiled bytes",len(binary))


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog",type=Path,help="local export from export.ps1")
    parser.add_argument("--cases",type=Path,help="private temporary file for the offline validation harness")
    args=parser.parse_args()
    compile_data(args.catalog,HERE.parent/"src/assets/context.bin",args.cases)
