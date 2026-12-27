"""Build compact data in advance. No Python or font rendering needed in game."""
import csv,sys,re,struct
from pathlib import Path
root=Path(__file__).resolve().parent
env=Path(sys.argv[sys.argv.index('--inputs')+1]) if '--inputs' in sys.argv else root.parent
env_rules=root.parent/'lexicon'
sys.path.insert(0,str(env_rules))
from word_index import pack
out=root/'assets'
out.mkdir(exist_ok=True)
atlas=out/'type.bin'
glyph=struct.Struct('<HB32s')

def extra_characters():
    path=root/'extra-glyphs.txt'
    return set(''.join(path.read_text(encoding='utf-8-sig').splitlines())) if path.exists() else set()

def hand_glyphs(glyphs,path):
    for line in path.read_text(encoding='utf8').splitlines():
        if not line or line.startswith(';'):continue
        c,top,*rows=line.split()
        y=int(top)
        w=len(rows[0])
        if not (0<=y<=16-len(rows) and 0<w<16 and '#' in ''.join(rows)
                and all(len(r)==w and set(r)<={'#','.'} for r in rows)):
            raise ValueError(f'Invalid glyph {c} in {path.name}')
        bitmap=bytearray(32)
        for i,row in enumerate(rows,y):
            bits=int(row.replace('#','1').replace('.','0'),2)
            struct.pack_into('>H',bitmap,2*i,bits<<(16-w))
        glyphs[ord(c)]=(w+1,bitmap)

def write_type(glyphs,charset):
    # Keep hand-drawn overrides on both full and incremental builds.
    for name in ('ipa-glyphs.txt','han-glyphs.txt'):
        hand_glyphs(glyphs,root/name)
    remaining=charset-set(map(chr,glyphs))-{'\u00a0'}
    if remaining:
        from PIL import Image,ImageDraw,ImageFont
        font=ImageFont.truetype(str(env/'pixel.ttf'),12)
        def bitmap(c):
            im=Image.new('1',(16,16))
            ImageDraw.Draw(im).text((0,-1),c,font=font,fill=1)
            return im.tobytes()
        # The base font draws an empty box for unsupported code points.
        box=bitmap('\u0378')
        for c in remaining:
            glyphs[ord(c)]=(min(16,round(font.getlength(c))),bitmap(c))
        missing=[chr(code) for code,(_,bits) in glyphs.items() if bits==box and code!=0xa0]
        if missing:raise ValueError('Missing pixel glyphs: '+''.join(sorted(missing)))
    glyphs[0xa0]=glyphs[ord(' ')]
    with atlas.open('wb') as data:
        data.write(struct.pack('<I',len(glyphs)))
        for code,(width,bitmap) in sorted(glyphs.items()):
            data.write(glyph.pack(code,width,bitmap))
    print(len(glyphs),'glyphs')

def read_type():
    raw=atlas.read_bytes()
    glyphs={c:(w,b) for c,w,b in glyph.iter_unpack(raw[4:])}
    if len(glyphs)!=struct.unpack_from('<I',raw)[0]:
        raise ValueError('Invalid glyph count')
    return glyphs

if '--ipa-only' in sys.argv or '--glyphs-only' in sys.argv:
    write_type(read_type(),extra_characters() if '--glyphs-only' in sys.argv else set())
    sys.exit()

def pack_words(words):
    return pack(b'DWL',((w,tag+'|'+sense) for w,(tag,sense) in sorted(words.items())))

def overrides(path):
    for row in path.read_text(encoding='utf8').splitlines():
        if not row or row.startswith('#'):continue
        pos,data=row.split('|')
        for pair in data.split():
            word,meaning=pair.replace('~',' ').split('=')
            yield word,(pos,meaning)

def translate(translation):
    for line in translation.split('\\n'):
        m=re.match(r'^(n|vi|vt|v|pron|adv|a|adj|prep|interj|conj|int|num|aux|det|art)\.\s*(.+)',line)
        if not m:continue
        tag={'vi':'v','vt':'v','a':'adj','interj':'int'}.get(m[1],m[1])+'.'
        senses=[]
        s=re.sub(r'\([^)]*\)|（[^）]*）|\[[^\]]*\]','',m[2])
        for segment in re.split('[；;，,、/]',s):
            x=segment.strip(' 。')
            if not re.search(r'[\u4e00-\u9fff]',x) or re.search(r'复数|分词|过去式|单数|网络|缩写|时态|第.*人称|生物学|[<>{}]',x) or len(x)>13:continue
            if x not in senses:senses.append(x)
            if len(senses)==2:break
        if senses:
            return tag,'，'.join(senses) if sum(map(len,senses))<=13 else senses[0]

if '--extension-only' in sys.argv:
    from extension import expand
    from word_index import records
    core={key.decode('ascii') for key,_ in records((out/'lex.bin').read_bytes(),b'DWL')}
    glyphs=set(map(chr,read_type()))
    reviewed=dict(overrides(env_rules/'extra-words.txt'))
    extra=expand(env/'ecdict.csv',core,glyphs,reviewed,translate)
    # Keep dialogue spellings exact. Never derive new words from misspellings or NPC names.
    seen=set(reviewed)
    for word,entry in overrides(env_rules/'mod-words.txt'):
        if (word in core or word in seen or not word or word!=word.lower() or
                not all(entry) or set(''.join(entry))-glyphs):
            raise ValueError(f'Duplicate, invalid or unrenderable mod entry: {word} {entry}')
        seen.add(word)
        extra[word]=entry
    index=pack_words(extra)
    (out/'extra.bin').write_bytes(index)
    print(len(extra),'additional entries',len(index),'bytes')
    sys.exit()

def frequencies(name):
    rows=(env/name).read_text(encoding='utf-8-sig').splitlines()
    if not rows:raise ValueError('Empty word list: '+name)
    return {word:int(count) for word,count in (row.split() for row in rows)}

# Require every source on a full rebuild. Missing inputs used to silently shrink the lexicon.
corpora={name:frequencies(name+'.tsv') for name in ('formcounts','extraforms','festivalforms')}
forms=corpora['formcounts']
targets=set().union(*corpora.values())
words=dict(overrides(root/'core.txt'))
for v,zh in [('pick','取回，捡起'),('drop','把东西送到，放下')]:
    for ob in ('it','them','him','her','me','us','you'):
        words[v+' '+ob+(' up' if v=='pick' else ' off')]=('phr.',zh if ob in ('it','them') else ('接人' if v=='pick' else '送人到某地'))
for p in "he she it that there what who how".split():
    words.setdefault(p+"'ll",('abbr.',p+' will'))
    words.setdefault(p+"'d",('abbr.',p+' would 或 '+p+' had'))
    words.setdefault(p+"'s",('abbr.',p+' is 或 '+p+' has'))
for p in "would should could must might".split():
    words.setdefault(p+"'ve",('abbr.',p+' have'))
print('Hand rules:',len(words))
# Candidate roots are only used to locate real ECDICT exchange records.
# No suffix heuristics or extra allocations are needed at lookup time.
roots=set()
for w in targets | words.keys():
    if w.endswith("'s"):roots.add(w[:-2])
    for suffix in ('s','es','ies','ing','ed','er','est'):
        if len(w)>=len(suffix)+3 and w.endswith(suffix):
            stem=w[:-len(suffix)]
            roots.update((stem,stem+'e'))
            if suffix=='ies':roots.add(stem+'y')
            if stem[-1]==stem[-2]:roots.add(stem[:-1])
raw={}
def common(d):
    return d.isdigit() and 0<int(d)<=9000
freq=set()
with open(env/'ecdict.csv',encoding='utf-8-sig',newline='') as f:
    for d in csv.DictReader(f):
        w=d['word']
        if not re.fullmatch("[a-z][a-z'-]{0,26}",w):continue
        base=common(d['frq']) or common(d['bnc']) or w in words or set(d['tag'].split())&{'zk','gk','cet4'}
        if not(base or w in targets or w in roots):continue
        attrs=dict(t.split(':',1) for t in d['exchange'].split('/') if ':' in t)
        raw[w]=(translate(d['translation']),attrs)
        if base and w not in forms:freq.add(w)
for w,(entry,attrs) in raw.items():
    if w in words:continue
    lemma=attrs.get('0')
    direct=words.get(lemma) or raw.get(lemma,(None,))[0]
    if direct and attrs.get('1','') in ('s','s3','3s','3','p','d','dp','pd','i') and lemma!=w:entry=direct
    if entry and (w in targets or w in freq or w+"'s" in targets):words[w]=entry
for w,(entry,a) in raw.items():
    meaning=words.get(w,entry)
    if not meaning:continue
    for k in ('s','3','i','d','p','r','t'):
        v=a.get(k,'')
        # Anticipate quantity-dependent plurals and verb forms absent in static strings.
        productive=w in words and ((k=='s' and meaning[0]=='n.') or (k in ('3','p','d','i') and meaning[0]=='v.'))
        if v and (v in targets or w in freq or productive) and re.fullmatch("[a-z][a-z'-]+",v):
            words.setdefault(v,meaning)
for w in targets:
    if w.endswith("'s") and w not in words and w[:-2] in words:words[w]=('poss.',words[w[:-2]][1].split('，')[0]+'的')
for w in list(words):
    if len(w)>25:words.pop(w)
# Corrections for an individual spelling must not change derivations or drop inflections.
words.update(overrides(env_rules/'words.txt'))
for name,counts in corpora.items():
    missed=counts.keys()-words.keys()
    print(name,len(counts)-len(missed),'/',len(counts),'forms. Missing:',sorted(missed)[:60])
    required=missed if name=='festivalforms' else {w for w in missed if '-' in w}
    if required:
        raise ValueError('Review missing words in '+name+': '+', '.join(sorted(required)))
charset=set(map(chr,range(32,127)))|set('’？！……，；。·、—（）查无释义暂未收录对话发音单词整句当前英文切换示例关闭读音系统语音未找到请安装英语包已开启暂停按住再试分开左键返回谷语鼠标移到词上查看释义朗听慢速下一条空格游戏使用可在设置中将语言改为英文需要')
charset.update('十字键选词整页慢读松开退出按住查词方向换行')
charset.update('其他义…')
charset.update('昨日唱片常查词句左右切换上下选择朗读慢读返回昨天还没有记录次语音不可用')
for name in ('dialogue','neighbors','phrases','evidence'):
    for row in (env_rules/(name+'.tsv')).read_text(encoding='utf8').splitlines():
        if row and not row.startswith('#'):
            charset.update(''.join(row.split('\t')[-4:]))
charset.update(extra_characters())
for part,cn in words.values():
    charset.update(cn)
index=pack_words(words)
(out/'lex.bin').write_bytes(index)
print(len(words),'entries',len(index),'bytes')
if '--lex-only' in sys.argv:sys.exit()
write_type({},charset)
