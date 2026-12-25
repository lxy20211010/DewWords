using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DewWords;

// One packed index format for sorted ASCII keys and UTF-8 values. No string table at startup.
internal sealed class WordIndex
{
    private readonly byte[] file;
    private readonly int first;
    public readonly int Count;
    public WordIndex(string path,string magic)
    {
        file=File.ReadAllBytes(path);
        if(file.Length<12||!file.AsSpan(0,4).SequenceEqual(Encoding.ASCII.GetBytes(magic)))throw new InvalidDataException("Invalid word index");
        Count=Read(4);
        if(Count<1||Count>1000000)throw new InvalidDataException("Invalid word count");
        first=12+4*Count;
        if(first>file.Length||Pos(0)!=first||Pos(Count)!=file.Length)throw new InvalidDataException("Truncated word index");
        for(int i=0;i<Count;i++){
            int start=Pos(i),end=Pos(i+1);
            if(end<=start||end>file.Length||Array.IndexOf(file,(byte)0,start,end-start)<=start)
                throw new InvalidDataException("Invalid word record");
        }
    }
    private int Read(int offset)=>BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(offset,4));
    private int Pos(int i)=>first+Read(8+i*4);
    public int Find(ReadOnlySpan<char> key)
    {
        int lo=0,hi=Count-1;
        while(lo<=hi){
            int mid=(lo+hi)>>1,p=Pos(mid),j=0;
            while(j<key.Length&&file[p+j]==key[j])j++;
            int diff=(j<key.Length?key[j]:0)-file[p+j];
            if(diff==0)return mid;
            if(diff>0)lo=mid+1;else hi=mid-1;
        }
        return -1;
    }
    public ReadOnlySpan<byte> Value(int id)
    {
        int s=Pos(id),end=Pos(id+1);
        int a=Array.IndexOf(file,(byte)0,s,end-s)+1;
        return file.AsSpan(a,end-a);
    }
}

internal sealed class Lexicon
{
    private readonly WordIndex words;
    internal readonly WordIndex? Sounds;
    internal readonly ContextIndex? Context;
    public int Count=>words.Count;
    public Lexicon(string path,Action<string>? warn=null)
    {
        words=new WordIndex(path,"DWL1");
        string dir=Path.GetDirectoryName(path)!;
        try{Context=new ContextIndex(Path.Combine(dir,"context.bin"));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or FormatException){
            warn?.Invoke("Context dictionary unavailable. Basic lookup remains enabled. "+ex.Message);
        }
        try{Sounds=new WordIndex(Path.Combine(dir,"ipa.bin"),"DWI1");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){
            warn?.Invoke("Pronunciation dictionary unavailable. Basic lookup remains enabled. "+ex.Message);
        }
    }
    public int Find(ReadOnlySpan<char> key)=>words.Find(key);
    public (string Type,string Meaning) ReadTerms(int n)
    {
        if(n<0)return ("","暂未收录");
        var value=words.Value(n);
        int split=value.IndexOf((byte)'|');
        return (Encoding.UTF8.GetString(value[..split]),Encoding.UTF8.GetString(value[(split+1)..]));
    }
}

internal readonly record struct Area(int X,int Y,int W,int H)
{
    public bool Hit(int x,int y)=>x>=X && x<X+W && y>=Y && y<Y+H;
}
internal readonly record struct Mark(int Start,int End,Area Box);
internal readonly record struct Entry(string Head,string Tag,string Meaning,int Last,string? Other=null,string? Note=null,string? Ipa=null);
internal interface IMetrics
{
    int Height {get;}
    float Step(string s,int index);
    bool Wrap(string s,int index,int x,int width);
}
internal sealed class Page
{
    public readonly string Text;
    public readonly List<Mark> Marks=new(32);
    private readonly Entry[] entries;
    private readonly WordIndex? sounds;
    private readonly int[] group;
    private readonly string lower;
    public readonly string VoiceText;
    private static bool Alpha(char c)=>c is >= 'a' and <= 'z';

    // Leave repeated false starts in the original dialogue, but focus the complete word.
    // Only skip an unknown short prefix followed by a longer matching word.
    private static bool IsFalseStart(string text,int start,int end,Lexicon lex)
    {
        if(end==text.Length)return false;
        bool dashed=text[end]=='-';
        if(!dashed&&(end-start>2||text[end]!='.'))return false;
        var tail=text.AsSpan(dashed?end+1:end);
        if(!tail.StartsWith("...",StringComparison.Ordinal))return false;
        tail=tail[3..].TrimStart(' ');
        var prefix=text.AsSpan(start,end-start);
        return tail.Length>prefix.Length&&Alpha(tail[prefix.Length])&&tail.StartsWith(prefix,StringComparison.Ordinal)&&lex.Find(prefix)<0;
    }

    // The gold suffix belongs to the amount, not to the selectable words.
    internal static bool GoldSuffix(string text,int i)=>i>0&&text[i] is 'g' or 'G'&&
        text[i-1] is >= '0' and <= '9'&&(i+1==text.Length||!char.IsLetter(text[i+1]));
    public Page(string text, int x,int y,int width,IMetrics metrics,Lexicon lex,List<ContextIndex.Rule>? annotations=null)
    {
        Text=text;
        sounds=lex.Sounds;
        lower=text.ToLowerInvariant().Replace('’','\'').Replace('‘','\'').Replace('\u2010','-').Replace('\u2011','-');
        VoiceText=text.Replace('^',' ').Replace('\r',' ').Replace('\n',' ').Replace('~',' ');
        float pen=0, begin=0;
        int start=-1;
        void Complete(int end)
        {
            if(start<0)return;
            if(!IsFalseStart(lower,start,end,lex))
                Marks.Add(new Mark(start,end,new Area(x+(int)begin,y,Math.Max(1,(int)pen-(int)begin),metrics.Height)));
            start=-1;
        }
        for(int i=0;i<text.Length;i++)
        {
            char c=lower[i];
            if(c=='^'||c=='\n'||metrics.Wrap(text,i,(int)pen,width))
            {
                Complete(i); y+=metrics.Height; pen=0;
                if(c is ' ' or '^' or '\n')continue;
            }
            // Include the apostrophe in jack-o'-lantern, but leave quotes and trailing dashes out.
            bool join=start>=0&&(c is '\'' or '-')&&i+1<lower.Length&&
                (Alpha(lower[i+1])||c=='\''&&lower[i+1]=='-'&&i+2<lower.Length&&Alpha(lower[i+2]));
            // Only join dotted initials when the dictionary has the abbreviation (a.m., p.m.).
            bool dotted=c=='.'&&start>=0&&i==start+1&&i+2<lower.Length&&lower[i+2]=='.'&&lex.Find(lower.AsSpan(start,3))>=0;
            bool inWord=Alpha(c)&&!GoldSuffix(text,i)||join||dotted;
            if(inWord&&start<0){start=i;begin=pen;}
            if(!inWord)Complete(i);
            pen+=metrics.Step(text,i);
        }
        Complete(text.Length);
        // A soft wrap on the daily posting is still an internal word separator.
        if(text.Contains('\n'))lower=lower.Replace('\n',' ');
        group=new int[Marks.Count];
        entries=new Entry[Marks.Count];
        BuildEntries(lex,annotations);
    }

    private void BuildEntries(Lexicon lex,List<ContextIndex.Rule>? annotations)
    {
        // One range drives highlighting, pad navigation and speech.
        for(int start=0;start<Marks.Count;){
            var entry=Resolve(lex,annotations,start);
            entries[start]=entry;
            for(int j=start;j<=entry.Last;j++)group[j]=start;
            start=entry.Last+1;
        }
    }

    private Entry Resolve(Lexicon lex,List<ContextIndex.Rule>? annotations,int start)
    {
        int limit=start;
        while(limit+1<Marks.Count&&limit-start+1<ContextIndex.MaxWords&&Adjacent(limit))limit++;
        if(annotations!=null){
            var exact=Match(annotations,start,limit);
            if(exact!=null)return FromRule(start,exact);
            // A longer general phrase must not swallow an annotated word inside it.
            for(int next=start+1;next<=limit;next++){
                if(Match(annotations,next,Marks.Count-1)==null)continue;
                limit=next-1;
                break;
            }
        }
        var candidates=lex.Context?.StartingWith(lower[Marks[start].Start..Marks[start].End]);
        var rule=Match(candidates,start,limit);
        for(int end=limit;;end--){
            if(rule!=null&&end-start+1==rule.Words)return FromRule(start,rule);
            int id=lex.Find(Span(start,end));
            if(id<0&&end>start)continue;
            // Match ordinal suffixes only next to numbers, never as standalone words.
            int offset=Marks[start].Start;
            if(id<0&&offset>0&&char.IsDigit(lower[offset-1])&&Marks[end].End-offset==2)
                id=lex.Find(string.Concat("-",Span(start,end)));
            var (tag,meaning)=lex.ReadTerms(id);
            return new Entry(Head(start,end),tag,meaning,end);
        }
    }

    private Entry FromRule(int start,ContextIndex.Rule rule)
    {
        int end=start+rule.Words-1;
        return new Entry(Head(start,end),rule.Tag,rule.Meaning,end,rule.Other,rule.Note);
    }
    private string Head(int start,int end)=>Text[Marks[start].Start..Marks[end].End].Replace('\n',' ');

    private bool Adjacent(int i)=>Marks[i].End+1==Marks[i+1].Start&&lower[Marks[i].End]==' ';
    private ReadOnlySpan<char> Span(int first,int last)=>lower.AsSpan(Marks[first].Start,Marks[last].End-Marks[first].Start);

    private ContextIndex.Rule? Match(List<ContextIndex.Rule>? rules,int start,int limit)
    {
        if(rules==null)return null;
        foreach(var rule in rules){
            int end=start+rule.Words-1;
            if(end>limit||!Span(start,end).SequenceEqual(rule.Target))continue;
            bool atStart=start==0||lower.AsSpan(Marks[start-1].End,Marks[start].Start-Marks[start-1].End).Contains('^');
            ReadOnlySpan<char> before=atStart?"^":Adjacent(start-1)?Span(start-1,start-1):"";
            ReadOnlySpan<char> after=end+1<Marks.Count&&Adjacent(end)?Span(end+1,end+1):"";
            if(rule.Fits(before,after))return rule;
        }
        return null;
    }

    public int Hit(int x,int y,int visible)
    {
        for(int n=0;n<Marks.Count;n++)
        {
            var hit=Marks[n].Box;
            if(y<hit.Y)return -1;
            if(y>=hit.Y+hit.H)continue;
            // Count only internal spaces in a phrase, never the gap between unrelated words.
            if(n<entries[group[n]].Last && Marks[n+1].Box.Y==hit.Y)
                hit=hit with { W=Marks[n+1].Box.X-hit.X };
            if(hit.Hit(x,y))
            {
                int root=group[n];
                return Marks[entries[root].Last].End<=visible?root:-1;
            }
        }
        return -1;
    }
    public Area Anchor(int focus)
    {
        int root=group[focus],left=focus,right=focus,y=Marks[focus].Box.Y;
        while(left>root&&Marks[left-1].Box.Y==y)left--;
        while(right<entries[root].Last&&Marks[right+1].Box.Y==y)right++;
        var start=Marks[left].Box;
        var end=Marks[right].Box;
        return start with {W=end.X+end.W-start.X};
    }
    // Decode at most once per selected group. Empty means checked but unverified.
    public Entry Lookup(int n)
    {
        ref Entry entry=ref entries[n];
        if(sounds!=null&&entry.Ipa==null&&group[n]==n)
            entry=entry with{Ipa=Pronunciation(sounds,n,entry.Last)};
        return entry;
    }
    private string Pronunciation(WordIndex index,int start,int end)
    {
        int id=index.Find(Span(start,end));
        if(id<0)return "";
        var ipa=index.Value(id);
        if(!ipa.IsEmpty)return Encoding.UTF8.GetString(ipa);

        // Only context-dependent entries have an empty record. Never cross a hard break.
        int left=start>0&&Adjacent(start-1)?index.Find(string.Concat("<",Span(start-1,end))):-1;
        int right=end+1<Marks.Count&&Adjacent(end)?index.Find(string.Concat(">",Span(start,end+1))):-1;
        if(left<0&&right<0)return "";
        if(left>=0&&right>=0&&!index.Value(left).SequenceEqual(index.Value(right)))return "";
        return Encoding.UTF8.GetString(index.Value(left>=0?left:right));
    }
    public bool Visible(int n,int seen)=>n>=0&&n<Marks.Count&&group[n]==n&&Marks[entries[n].Last].End<=seen;
    // The same groups drive hover and controller focus. Only walk a new row on an input edge.
    public int StepWord(int n,int sign,int seen)
    {
        int next=sign<0 ? (n==0?-1:group[n-1]) : entries[n].Last+1;
        return Visible(next,seen)?next:n;
    }
    // A phrase can wrap. Keep the row actually reached so reversing direction
    // can return to the previous line even if the selected phrase starts there.
    public int StepLine(int origin,int sign,int seen,ref int column,out int focus)
    {
        var here=Anchor(origin);
        if(column==int.MinValue)column=here.X+here.W/2;
        int from=here.Y,n=group[origin];
        focus=origin;
        int best=n,distance=int.MaxValue,row=from;
        for(int k=origin+sign;k>=0&&k<Marks.Count;k+=sign){
            var box=Marks[k].Box;
            int root=group[k];
            if(box.Y==from||root==n)continue;
            if(row!=from&&row!=box.Y)break;
            row=box.Y;
            if(!Visible(root,seen))continue;
            var area=Anchor(k);
            int delta=Math.Abs(area.X+area.W/2-column);
            if(delta<distance){distance=delta;best=root;focus=k;}
            k=sign>0?entries[root].Last:root;
        }
        return best;
    }
}
