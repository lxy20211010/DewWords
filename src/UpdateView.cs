using System;
using StardewModdingAPI;

namespace DewWords;

// Optional last tab. Only the two labelled buttons can request an external page.
internal sealed class UpdateView
{
    private readonly record struct Caption(string Text,int Width);
    private readonly record struct Button(Caption Label,Area Box,UpdateSite? Site);
    private readonly Artwork art;
    private readonly Func<UpdateSite,bool> open;
    private readonly Caption versions,shortVersion,hint,keys,padKeys;
    private readonly Button[] buttons;
    private int selected,scale,center,versionY,versionSize,footerY;
    private bool showHint;
    private Caption heading;
    private Caption? feedback;
    private const int DoubleClickMs=500;
    private Area lastTarget;
    private long repeatUntil;
    internal bool Active {get;private set;}
    internal bool Highlight {get;private set;}
    internal string Label=>Highlight?"有新版":"更新";

    internal UpdateView(Artwork art,UpdateNotice notice,Func<UpdateSite,bool> open)
    {
        this.art=art;this.open=open;
        Highlight=notice.Highlight;
        versions=Measure($"当前版本 {notice.Current}    新版 {notice.Latest}");
        shortVersion=Measure($"新版 {notice.Latest}");
        hint=Measure("打开网页查看更新内容，需手动安装");
        keys=Measure("上下选择  Enter 确认  Esc 返回");
        padKeys=Measure("上下选择  A 确认  B 返回");
        buttons=new Button[]{
            new(Measure("打开 Nexus Mods"),default,UpdateSite.Nexus),
            new(Measure("打开 GitHub"),default,UpdateSite.GitHub),
            new(Measure("暂不更新"),default,null)
        };
    }
    private Caption Measure(string text)=>new(text,art.Length(text,1));
    internal void Resize(Area bounds,int top,int size)
    {
        center=bounds.X+bounds.W/2;
        scale=size;
        footerY=bounds.Y+bounds.H-20-16*scale;
        int room=footerY-top;
        showHint=room>=110*scale;
        int available=bounds.W-54;
        heading=versions.Width<=available?versions:shortVersion.Width<=available?shortVersion:Measure("发现新版");
        versionSize=heading.Width*scale<=available?scale:1;
        int step=Math.Min(32*scale,(room-(showHint?46:22)*scale)/buttons.Length);
        versionY=top+(room-step*buttons.Length-(showHint?42:20)*scale)/2;
        int y=versionY+(showHint?42:20)*scale;
        int width=176*scale;
        for(int i=0;i<buttons.Length;i++)
            buttons[i]=buttons[i] with {Box=new(center-width/2,y+i*step,width,step-2*scale)};
    }
    internal void Show()
    {
        Active=true;
        Highlight=false;
        selected=buttons.Length-1;
        feedback=null;
        lastTarget=default;
    }
    // Keep the completed target alive across Back, even when a different action
    // now occupies those pixels. Other buttons remain immediately usable.
    private void Remember(Area target)
    {
        lastTarget=target;
        repeatUntil=Environment.TickCount64+DoubleClickMs;
    }
    // Allow a little pointer drift without blocking the rest of the newly visible row.
    private static Area ClickArea(int x,int y)=>new(x-6,y-6,13,13);
    internal void RememberBack(int x,int y)=>Remember(ClickArea(x,y));
    internal bool Repeated(int x,int y)=>lastTarget.Hit(x,y)&&Environment.TickCount64<repeatUntil;
    internal void Back(){Active=false;lastTarget=default;}
    internal void Move(SButton button)
    {
        if(button is SButton.DPadUp or SButton.Up)selected=(selected+buttons.Length-1)%buttons.Length;
        if(button is SButton.DPadDown or SButton.Down)selected=(selected+1)%buttons.Length;
    }
    internal void Click(int x,int y)
    {
        if(Repeated(x,y))return;
        foreach(var button in buttons)
            if(button.Box.Hit(x,y)){Activate(button,ClickArea(x,y));return;}
    }
    internal void Confirm()=>Activate(buttons[selected],buttons[selected].Box);
    private void Activate(Button button,Area returnTarget)
    {
        if(button.Site is not { } site){Back();Remember(returnTarget);return;}
        if(lastTarget==button.Box&&Environment.TickCount64<repeatUntil)return;
        selected=buttons.Length-1;
        Remember(button.Box);
        feedback=Measure(open(site)?"已请求打开网页":"无法打开网页，请手动访问");
    }
    internal void Draw(IBlit b,bool pad)
    {
        void Center(Caption caption,int y,int size,int color)=>
            art.Text(b,caption.Text,center-caption.Width*size/2,y,size,color);
        Center(heading,versionY,versionSize,0x365a2a);
        if(showHint)Center(hint,versionY+19*scale,scale,0x8b4721);
        for(int i=0;i<buttons.Length;i++){
            var area=buttons[i].Box;
            Artwork.Bar(b,area.X,area.Y,area.W,area.H,i==selected?0x486332:0xf3ad53);
            if(i==selected)Artwork.Bar(b,area.X,area.Y,3*scale,area.H,0x9d412a);
            Center(buttons[i].Label,area.Y+area.H/2-8*scale,scale,i==selected?0xffeda7:0x69301d);
        }
        Center(feedback??(pad?padKeys:keys),footerY,scale,0x365a2a);
    }
}
