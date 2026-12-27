"""Build a separate offline lookup tier without changing any core entries."""
import csv
import re


def expand(path, core, glyphs, reviewed, translate):
    for word, (tag, sense) in reviewed.items():
        if not word or word != word.lower() or not tag or not sense or set(tag+sense)-glyphs:
            raise ValueError(f"Invalid entry or missing glyphs: {word} {tag} {sense}")

    # Use a dictionary's attested inflections, not suffix guessing at runtime.
    forms = {"n.": {"s"}, "v.": {"3", "d", "p", "i"}, "adj.": {"r", "t"}}
    spelling = re.compile(r"[a-z]+(?:-[a-z]+)?")
    gloss = re.compile(r"[\u4e00-\u9fff]+(?:，[\u4e00-\u9fff]+)?")
    ignore = re.compile(r"人名|地名|姓氏|[男女][子性]?名|名[）)]|品牌|拼写|非正式|俚语|缩略|简称|音译")
    def common(rank):
        return rank.isdigit() and 0 < int(rank) <= 28000

    entries = dict(reviewed)
    inflected = {}
    with path.open(encoding="utf-8-sig", newline="") as file:
        for row in csv.DictReader(file):
            word = row["word"]
            if word in core or not 3 <= len(word) <= 25 or not spelling.fullmatch(word):
                continue
            if word not in reviewed and not (common(row["frq"]) or common(row["bnc"])
                    or row["tag"] or row["collins"] or row["oxford"]):
                continue
            senses = {}
            if word in reviewed:
                tag, sense = reviewed[word]
                senses[tag] = sense
            else:
                for line in row["translation"].split("\\n"):
                    entry = translate(line)
                    if entry is None or ignore.search(line):
                        continue
                    tag, sense = entry
                    if not gloss.fullmatch(sense) or set(sense)-glyphs:
                        continue
                    senses.setdefault(tag, sense)
                    entries.setdefault(word, entry)

            # Never copy a noun sense onto a verb or choose between conflicting roots.
            for token in row["exchange"].split("/"):
                kind, _, variant = token.partition(":")
                if not 3 <= len(variant) <= 25 or not spelling.fullmatch(variant):
                    continue
                for tag, sense in senses.items():
                    if kind in forms.get(tag, ()):
                        if inflected.setdefault(variant, (tag, sense)) != (tag, sense):
                            inflected[variant] = None
    for word, entry in inflected.items():
        if entry:
            entries.setdefault(word, entry)
    for word in core:
        entries.pop(word, None)
    if len(entries) < 24000:
        raise ValueError("Incomplete extension dictionary. Check ECDICT and font coverage.")
    return entries
