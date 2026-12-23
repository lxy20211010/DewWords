"""Build the optional offline US pronunciation index from a pinned CMUdict snapshot."""
from collections import defaultdict
from pathlib import Path
import hashlib, re, struct, sys

here = Path(__file__).resolve().parent
assets = here.parent / "src/assets"
# https://github.com/cmusphinx/cmudict  (terms in src/licenses/CMUdict.txt)
snapshot = "81917843c7f44ce2b094ac63873c2c7a4cf802040792c455ba3ca406891c3d22"
phones = dict(zip(
    "AA AE AH AO AW AY EH ER EY IH IY OW OY UH UW B CH D DH F G HH JH K L M N NG P R S SH T TH V W Y Z ZH".split(),
    "ɑː æ ʌ ɔː aʊ aɪ ɛ ɝ eɪ ɪ iː oʊ ɔɪ ʊ uː b tʃ d ð f ɡ h dʒ k l m n ŋ p r s ʃ t θ v w j z ʒ".split(),strict=True))
weak = {"AH":"ə", "ER":"ɚ", "IY":"i", "UW":"u"}
# Put stress before the syllable's onset. NG cannot start an English syllable.
clusters = set("bl br dr fl fr ɡl ɡr kl kr kw pl pr tr tw θr ʃr sk sl sm sn sp st sw skr skw spl spr str bj fj hj kj mj pj vj".split())

def transcribe(seq):
    vowels = [i for i,p in enumerate(seq) if p[-1].isdigit()]
    if not vowels or sum(p.endswith("1") for p in seq)!=1:
        return None
    symbols = [phones[p.rstrip("012")] for p in seq]
    for n,i in enumerate(vowels):
        phone,stress = seq[i][:-1],seq[i][-1]
        if stress=="0":
            symbols[i] = weak.get(phone,symbols[i])
        elif len(vowels)>1:
            onset = 0
            if n:
                onset = i
                if i>vowels[n-1]+1 and seq[i-1]!="NG":
                    onset -= 1
                    while onset>vowels[n-1]+1 and "".join(symbols[onset-1:i]) in clusters:
                        onset -= 1
            symbols[onset] = ("ˈ" if stress=="1" else "ˌ")+symbols[onset]
    return "".join(symbols)

def headwords():
    raw = (assets/"lex.bin").read_bytes()
    magic,n = struct.unpack_from("<4sI",raw)
    if magic!=b"DWL1":
        raise ValueError("Unknown lexicon format")
    offset = struct.unpack_from(f"<{n+1}I",raw,8)
    data = raw[12+4*n:]
    entries = (data[i:j].split(b"\0",1) for i,j in zip(offset,offset[1:]))
    # A dictionary pronunciation of a name need not be the intended one for an NPC.
    return {key.decode("ascii"):not value.startswith(b"name|") for key,value in entries}

def dictionary(path,words):
    raw = path.read_bytes()
    if hashlib.sha256(raw).hexdigest()!=snapshot:
        raise ValueError("CMUdict changed. Review the new snapshot before publishing.")
    variants = defaultdict(set)
    for line in raw.decode("utf8").splitlines():
        key,*seq = line.split("#",1)[0].split()
        key = key.partition("(")[0]
        if words.get(key) and len(key)>1:
            variants[key].add(transcribe(seq))
    # Do not guess which variant, homograph or inflection the user meant.
    return {w:next(iter(v)) for w,v in variants.items() if len(v)==1 and None not in v}

def apply_review(values):
    exact, contextual = set(),set()
    for line in (here/"ipa.tsv").read_text(encoding="utf8").splitlines():
        if not line or line.startswith("#"):
            continue
        keys,ipa,*condition = line.split("\t")
        for key in keys.split("|"):
            if not condition:
                if key in exact or key in contextual:
                    raise ValueError("Duplicate entry: "+key)
                exact.add(key)
                if ipa=="-":
                    values.pop(key,None)
                else:
                    values[key]=ipa
                continue
            # An empty value tells the reader to check immediate neighbours.
            side,neighbors = condition
            if side not in ("<",">") or key in exact or ipa=="-":
                raise ValueError(line)
            values[key]=""
            contextual.add(key)
            for word in neighbors.split("|"):
                match = "<"+word+" "+key if side=="<" else ">"+key+" "+word
                if match in values:
                    raise ValueError("Duplicate condition: "+match)
                values[match]=ipa

def pack(values):
    glyphs = {chr(c) for c,w,data in struct.iter_unpack("<HB32s",(assets/"type.bin").read_bytes()[4:]) if w and any(data)}
    glyphs.add(" ")
    allowed = set("".join(phones.values())+"ˈˌ ɚə")
    offsets,body = [],bytearray()
    for key,ipa in sorted(values.items()):
        if not re.fullmatch(r"[<>]?[a-z][a-z' -]*",key) or (ipa and (
                not set(ipa)<=allowed or ipa!=ipa.strip() or "  " in ipa or
                not re.search("[iɪʊuæɑʌɔəɛɚɝeo]",ipa) or re.search("[ˈˌ][ˈˌ ]|[ˈˌ]$|(?<![ɑɔiu])ː",ipa))):
            raise ValueError((key,ipa))
        value = f"/{ipa}/" if ipa else ""
        if set(value)-glyphs:
            raise ValueError(("Missing glyphs",set(value)-glyphs))
        offsets.append(len(body))
        body.extend((key+"\0"+value).encode("utf8"))
    n = len(offsets)
    output = struct.pack(f"<4sI{n+1}I",b"DWI1",n,*offsets,len(body))+body
    (assets/"ipa.bin").write_bytes(output)
    print("Packed",n,"records,",len(output),"bytes")

if __name__=="__main__":
    words = headwords()
    values = dictionary(Path(sys.argv[1]),words)
    print("Single dictionary readings:",len(values))
    apply_review(values)
    pack(values)
    print("Exact lexical entries:",sum(bool(values.get(w)) for w in words),"/",len(words))
    print("Context targets:",sum(not v for v in values.values()))
