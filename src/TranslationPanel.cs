using System;
using System.Collections.Generic;

namespace DewWords;

// Layout is computed on the key press, never in Draw. On small screens the
// same key cycles through panels before returning to the word definition.
internal sealed class TranslationPanel
{
    public const string Example="能帮我送两个鸡蛋过去吗？\n我会在中午前给庄稼浇水。";
    private readonly string heading;
    private readonly List<string> lines=new();
    private readonly int x,y,width,height,scale,rows;
    private int first,hintX,hintScale,nextX,backX,keyScale;
    private string next="",back="";
    private bool title;
    internal FavoriteButton? Favorite {get;}
    internal TranslationPanel(Artwork art,string? text,int w,int h,int top,bool pad,string key,bool showWordHint=false,
        FavoriteButton? favorite=null,string favoriteKey="",bool fromMod=false)
    {
        heading=fromMod?"模组译文":text?.StartsWith(MenuTranslation.GlossNote,StringComparison.Ordinal)==true?"逐词参考":"整段翻译";
        width=Math.Min(w-16,820);
        x=(w-width)/2;
        scale=width<450||top<148?1:2;
        Favorite=favorite;
        int available=Math.Clamp(top-10,96,h-10);
        text=string.IsNullOrWhiteSpace(text)?"暂未找到这段文字的官方中文":text.Replace("\r\n","\n").Replace('\r','\n').Replace('^','\n');
        int start=0,used=0;
        for(int i=0;i<text.Length;i++){
            char ch=text[i];
            int delta=art.Advance(ch,scale);
            if(ch=='\n'||used+delta>width-52){
                lines.Add(text[start..i]);
                start=ch=='\n'?i+1:i;
                used=0;
            }
            if(ch!='\n')used+=delta;
        }
        if(start<text.Length)lines.Add(text[start..]);
        rows=Math.Min(lines.Count,Math.Max(1,(available-40-18*scale)/(17*scale)));
        height=40+18*scale+17*scale*rows;
        y=Math.Clamp(top-height-12,5,h-height-5);
        SetInput(art,pad,key,showWordHint,favoriteKey);
    }
    // Changing devices updates only the header. Keep the current translation page.
    internal void SetInput(Artwork art,bool pad,string key,bool showWordHint=false,string favoriteKey="")
    {
        int titleEnd=x+24+art.Length(heading,scale);
        int right=x+width-24,limit=right-titleEnd-12;
        int hintWidth=pad&&showWordHint?art.Length(Artwork.PadWordHint,1):0;
        if(Favorite!=null)limit=width-48-hintWidth-88;
        next=key+" 下一页";back=key+" 返回查词";
        int backWidth=art.Length(back,1);
        if(backWidth>limit){
            next="下一页";back="返回查词";
            backWidth=art.Length(back,1);
        }
        keyScale=backWidth*scale<=limit?scale:1;
        nextX=right-art.Length(next,keyScale);
        backX=right-backWidth*keyScale;
        title=true;
        if(Favorite!=null){
            int available=Math.Min(nextX,backX)-x-24-hintWidth-14;
            int size=Favorite.Layout(art,favoriteKey,available,scale);
            title=titleEnd+8+size<=x+24+available;
            int start=title?titleEnd+8:x+24;
            Favorite.Place(start,y+18+8*scale);
            titleEnd=start+size;
        }
        // Native translation replaces the word bubble. Captured menus keep their own footer.
        hintScale=0;
        if(!pad||!showWordHint)return;
        int room=Math.Min(nextX,backX)-titleEnd;
        hintScale=hintWidth*scale+24<=room?scale:1;
        hintX=titleEnd+(room-hintWidth*hintScale)/2;
    }
    internal bool Next(){
        if(first+rows>=lines.Count)return false;
        first+=rows;
        return true;
    }
    internal void Draw(IBlit b,Artwork art)
    {
        Artwork.Frame(b,x,y,width,height);
        bool more=first+rows<lines.Count;
        if(title)art.Text(b,heading,x+24,y+18,scale,0x365A2A);
        Favorite?.Draw(b,art);
        if(hintScale>0)art.Text(b,Artwork.PadWordHint,hintX,y+18+8*(scale-hintScale),hintScale,0x365A2A);
        art.Text(b,more?next:back,more?nextX:backX,y+18+8*(scale-keyScale),keyScale,0x8B4721);
        for(int j=0;j<rows&&first+j<lines.Count;j++)
            art.Text(b,lines[first+j],x+24,y+20+(18+17*j)*scale,scale);
    }
}
