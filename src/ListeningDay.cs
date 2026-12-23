using System;
using System.Collections.Generic;
using System.Linq;

namespace DewWords;

// Only the six selected entries cross the save boundary. No Page, NPC or game references.
internal sealed record Track(string English,string? Chinese,bool Male,int Count);
internal sealed record RecordSide(int Day,Track[] Words,Track[] Lines)
{
    public int FormatVersion {get;init;}=1;
    internal bool Supported=>FormatVersion==1&&Valid(Words)&&Valid(Lines);
    internal bool ValidFor(int today)=>Day==today-1&&Supported;
    private static bool Valid(Track[]? tracks)=>tracks is {Length:<=3}&&Array.TrueForAll(tracks,t=>
        t!=null&&!string.IsNullOrWhiteSpace(t.English)&&t.English.Length<=ListeningDay.TextLimit&&
        t.Chinese?.Length is not >ListeningDay.TextLimit&&t.Count is >0 and <int.MaxValue);
}

internal sealed class ListeningDay
{
    internal const int TextLimit=1024;
    private const int DwellMs=600, TermLimit=512, LineLimit=128;
    private sealed class Tally
    {
        internal readonly string Text;
        internal string? Translation;
        internal bool Male;
        internal int Count,Page;
        internal Tally(string text)=>Text=text;
    }
    private readonly Dictionary<string,Tally> words=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Tally> lines=new(StringComparer.Ordinal);
    public readonly int Day;
    private int page,focus=-1;
    private long due;
    internal bool Waiting=>focus>=0;

    internal ListeningDay(int day)=>Day=day;
    internal void NewPage(){page++;focus=-1;}

    // Only arm on actual mouse movement or a changed controller selection.
    internal void Focus(int index,long now){focus=index;due=now+DwellMs;}
    internal void Observe(Page current,int index,long now,bool male)
    {
        if(focus<0)return;
        if(focus!=index){focus=-1;return;}
        if(now>=due)Word(current.Lookup(index),male);
    }
    internal void Word(Entry entry,bool male)
    {
        focus=-1;
        Add(words,TermLimit,entry.Head.Replace('’','\'').Replace('‘','\''),entry.Meaning,male);
    }
    internal void Line(string text,string? chinese,bool male)
    {
        focus=-1;
        Add(lines,LineLimit,text.Trim(),chinese,male);
    }
    private void Add(Dictionary<string,Tally> pool,int cap,string text,string? chinese,bool male)
    {
        if(text.Length==0||text.Length>TextLimit)return;
        if(!pool.TryGetValue(text,out var item)){
            if(pool.Count>=cap)return;
            pool.Add(text,item=new Tally(text));
        }
        // Hover, speech and slow repeat on the same page represent a single lookup.
        if(item.Count==0||item.Page!=page){item.Count++;item.Page=page;}
        if(chinese is {Length:>0 and <=TextLimit})item.Translation=chinese;
        item.Male=male;
    }
    private static Track[] Top(Dictionary<string,Tally> pool)=>pool.Values
        .OrderByDescending(t=>t.Count).Take(3)
        .Select(t=>new Track(t.Text,t.Translation,t.Male,t.Count)).ToArray();
    internal RecordSide? Finish()=>words.Count+lines.Count==0?null:new(Day,Top(words),Top(lines));
}
