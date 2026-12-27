using System;
using System.Collections.Generic;
using StardewValley;

namespace DewWords;

// Only the current page is typeset. Every continuation keeps the original audio and favorite target.
internal sealed class RecordRow
{
    internal readonly Track Track;
    internal readonly Favorite? Item;
    internal readonly bool Saved;
    private readonly List<string> lines=new();
    private readonly string title,meaning,source;
    private readonly string? ipa;
    private readonly int translated,context,sourceWidth,capacity;
    private readonly string[] parts;
    internal int LastPart=>Math.Max(0,parts.Length-1);

    internal static string DateLabel(int day)
    {
        var when=new WorldDate{TotalDays=day};
        return "春夏秋冬"[when.SeasonIndex]+" "+when.DayOfMonth+" 日";
    }

    internal RecordRow(Artwork art,Track track,Favorite? item,bool saved,bool notebook,int width,int capacity)
    {
        Track=track;Item=item;Saved=saved;this.capacity=capacity;
        if(notebook){
            source=DateLabel(item!.Day);
            if(item.Speaker is {Length:>0} speaker&&art.CanDisplay(speaker)){
                string suffix=" · "+source;
                int available=width*2/5-art.Length(suffix,1);
                if(available>=24)source=art.Fit(speaker,available,out _)+suffix;
            }
        }else source=track.Count+" 次";
        sourceWidth=art.Length(source,1);
        int limit=width-38-Math.Max(48,sourceWidth);
        Wrap(art,track.English,limit);
        title=Summary(art,0,limit);
        int pronunciation=art.IpaWidth(item?.Ipa);
        if(pronunciation>0&&pronunciation<=limit){
            if(art.Length(lines[0],1)+8+pronunciation<=limit)ipa=item!.Ipa;
            else lines.Add(item!.Ipa!);
        }
        translated=lines.Count;
        if(!string.IsNullOrWhiteSpace(track.Chinese))Wrap(art,track.Chinese,limit);
        meaning=lines.Count>translated?Summary(art,translated,limit):"";
        context=lines.Count;
        if(item?.Context is {Length:>0} example&&example!=track.English)Wrap(art,example,limit-6);
        int count=(lines.Count+capacity-1)/capacity;
        parts=count==1?Array.Empty<string>():new string[count];
        for(int i=0;i<parts.Length;i++)parts[i]=$"{i+1}/{count}";
    }

    private string Summary(Artwork art,int first,int limit)=>
        lines.Count==first+1?lines[first]:art.Fit(lines[first]+"…",limit,out _);

    private void Wrap(Artwork art,string text,int limit)
    {
        int start=0;
        while(start<text.Length){
            int end=start,pause=-1,used=0;
            while(end<text.Length&&text[end]!='\n'&&(used+=art.Advance(text[end],1))<=limit){
                if(text[end]==' ')pause=end;
                end++;
            }
            if(end<text.Length&&!char.IsWhiteSpace(text[end])&&pause>start)end=pause;
            end=Math.Max(start+1,end);
            lines.Add(text[start..end].TrimEnd());
            start=end;
            while(start<text.Length&&char.IsWhiteSpace(text[start]))start++;
        }
    }

    internal void Draw(IBlit b,Artwork art,Area area,int s,bool active,int part)
    {
        var (left,top,w,h)=area;
        Artwork.Bar(b,left,top,w,h-s,active?0xfff0b2:0xffdc95);
        if(active)Artwork.Bar(b,left,top,3*s,h-s,0x9d412a);
        int mid=top+h/2;
        if(Item!=null)b.Draw(Saved?48:32,16,13,13,left+7*s,mid-7*s,13*s,13*s,0xffffff);
        int right=left+w-8*s,x=left+25*s;
        bool multi=active&&parts.Length>0;
        art.Text(b,source,right-sourceWidth*s,mid-(multi?16:8)*s,s,0x81512e);
        if(multi)art.Text(b,parts[part],right-48*s,mid,s,0x81512e);
        if(!active){
            int y=mid-(meaning.Length>0?16:8)*s;
            art.Text(b,title,x,y,s);
            art.Text(b,meaning,x,y+16*s,s,0x8b4721);
            return;
        }
        int first=part*capacity,last=Math.Min(first+capacity,lines.Count);
        int lineY=mid-(last-first)*8*s;
        for(int i=first;i<last;i++,lineY+=16*s){
            if(i>=context){
                Artwork.Bar(b,x,lineY+2*s,2*s,12*s,0x899e41);
                art.Text(b,lines[i],x+6*s,lineY,s,0x455d2b);
            }else{
                int end=art.Text(b,lines[i],x,lineY,s,i<translated?0x532c1c:0x8b4721);
                if(i==0&&ipa!=null)art.Text(b,ipa,end+8*s,lineY,s,0x81512e);
            }
        }
    }
}
