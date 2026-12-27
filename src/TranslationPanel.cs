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
    private readonly int width,scale,top,screenWidth,screenHeight;
    private readonly Area anchor;
    private int x,y,height,rows,tip;
    private int first,hintX,hintScale,nextX,backX,keyScale;
    private string next="",back="";
    private bool title;
    internal FavoriteButton? Favorite {get;}
    private bool More=>first+rows<lines.Count;
    internal Area Navigation {
        get{
            int left=More?nextX:backX;
            return new(left-6,y+14+8*(scale-keyScale),x+width-24-left+12,16*keyScale+8);
        }
    }
    internal Area Bounds=>new(x,y,width,height);
    internal bool Contains(int px,int py)=>Bounds.Hit(px,py);
    internal TranslationPanel(Artwork art,string? text,int w,int h,int top,bool pad,string key,bool showWordHint=false,
        FavoriteButton? favorite=null,string favoriteKey="",bool fromMod=false,StudyBar? dock=null,Area anchor=default)
    {
        if(fromMod&&text!=null&&text.StartsWith(SveDialogue.MachineNote,StringComparison.Ordinal)&&!text.Contains('\n')){
            heading="机翻参考";
            text=text[SveDialogue.MachineNote.Length..];
        }else heading=fromMod?"模组译文":text?.StartsWith(MenuTranslation.GlossNote,StringComparison.Ordinal)==true?"逐词参考":"整段翻译";
        width=showWordHint||dock!=null?StudyBar.FrameWidth(w):Math.Min(w-16,820);
        this.anchor=anchor;
        screenWidth=w;
        scale=width<450||top<148?1:2;
        Favorite=favorite;
        this.top=top;
        screenHeight=h;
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
        SetInput(art,pad,key,showWordHint,favoriteKey,dock);
    }
    // Keep the first visible line when switching devices or making space for the mouse bar.
    internal void SetInput(Artwork art,bool pad,string key,bool showWordHint=false,string favoriteKey="",StudyBar? dock=null)
    {
        int footer=dock?.Footprint??0;
        int space=Math.Clamp(top-(dock==null?10:22)-footer,96,screenHeight-10-footer);
        rows=Math.Min(lines.Count,Math.Max(1,(space-40-18*scale)/(17*scale)));
        height=40+18*scale+17*scale*rows+footer;
        if(dock!=null){
            var bounds=dock.Card(anchor,top,screenHeight,height);
            x=bounds.X;y=bounds.Y;
            tip=Artwork.Tip(bounds,anchor,screenHeight);
        }else{
            x=(screenWidth-width)/2;
            y=Math.Clamp(top-height-12,5,screenHeight-height-5);
            tip=-1;
        }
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
        if(!More)return false;
        first+=rows;
        return true;
    }
    internal void Draw(IBlit b,Artwork art,bool mouse=false,int mx=0,int my=0)
    {
        Artwork.Frame(b,x,y,width,height,tip);
        if(title)art.Text(b,heading,x+24,y+18,scale,0x365A2A);
        Favorite?.Draw(b,art,mouse&&Favorite.Bounds.Hit(mx,my));
        if(hintScale>0)art.Text(b,Artwork.PadWordHint,hintX,y+18+8*(scale-hintScale),hintScale,0x365A2A);
        if(mouse)StudyBar.DrawButton(b,art,More?next:back,Navigation,6,keyScale,0x8B4721,Navigation.Hit(mx,my));
        else art.Text(b,More?next:back,More?nextX:backX,y+18+8*(scale-keyScale),keyScale,0x8B4721);
        for(int j=0;j<rows&&first+j<lines.Count;j++)
            art.Text(b,lines[first+j],x+24,y+20+(18+17*j)*scale,scale);
    }
}
