using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// Only exists while the player is looking at the gramophone.
internal sealed class RecordMenu:IClickableMenu
{
    private readonly ModEntry mod;
    private readonly RecordView view;
    private readonly Voice? voice;
    private readonly ModOptions options;
    private readonly Artwork art;
    private ManualView? manual;
    private SettingsView? settings;
    private BindingsView? bindings;
    private MenuScroll scroll;
    internal bool Capturing=>bindings?.Capturing==true;
    private Texture2D? paper;
    internal RecordMenu(ModEntry mod,Artwork art,RecordSide? data,Voice? voice,ModOptions options,bool fromPad)
    {
        this.mod=mod;this.voice=voice;this.art=art;this.options=options;
        view=new RecordView(art,data,voice!=null,fromPad);
        Resize();
    }
    private void Resize(){
        view.Resize(Game1.uiViewport.Width,Game1.uiViewport.Height);
        manual?.Resize(Game1.uiViewport.Width,Game1.uiViewport.Height);
        settings?.Resize(Game1.uiViewport.Width,Game1.uiViewport.Height);
        bindings?.Resize(Game1.uiViewport.Width,Game1.uiViewport.Height);
        SetBounds();
    }
    private void SetBounds()
    {
        Area area=bindings?.Bounds??settings?.Bounds??manual?.Bounds??view.Bounds;
        xPositionOnScreen=area.X;yPositionOnScreen=area.Y;
        width=area.W;height=area.H;
    }
    private void OpenBook(bool pad)
    {
        try{
            // SMAPI owns the texture. Only request it on a deliberate open.
            paper??=mod.Helper.ModContent.Load<Texture2D>("assets/manual.png");
            if(paper.Width!=432||paper.Height!=426)throw new InvalidOperationException("Invalid manual sheet");
            manual=new ManualView(art,options,pad,Game1.uiViewport.Width,Game1.uiViewport.Height);
            voice?.Stop();
            SetBounds();
        }catch(Exception ex){
            mod.Monitor.LogOnce("Manual unavailable: "+ex.Message,LogLevel.Warn);
            view.BookFailed=true;
        }
    }
    private void OpenSettings()
    {
        voice?.Stop();
        settings=new SettingsView(art,options,Game1.uiViewport.Width,Game1.uiViewport.Height);
        SetBounds();
    }
    private void EditKeys(SettingsView draft)
    {
        voice?.Stop();
        bindings=new BindingsView(art,draft,options,view.Pad,Game1.uiViewport.Width,Game1.uiViewport.Height);
        SetBounds();
    }
    private void Preview()
    {
        if(voice==null||settings==null)return;
        settings.AudioError=false;
        try{voice.Preview(settings.Volume,settings.Rate);}
        catch(Exception ex){
            settings.AudioError=true;
            mod.Monitor.LogOnce("Preview unavailable: "+ex.Message,LogLevel.Warn);
        }
    }
    private void Back()
    {
        if(bindings!=null){
            if(!bindings.Cancel()){bindings=null;SetBounds();}
            return;
        }
        if(settings!=null){
            voice?.Stop();
            if(!settings.SaveFailed&&settings.Changed(options)&&
                !mod.SaveSettings(settings.Volume,settings.Rate,settings.Pickups,settings.LookupHint,settings.Bindings)){
                settings.SaveFailed=true;
                return;
            }
            settings=null;SetBounds();return;
        }
        if(manual==null){exitThisMenu();return;}
        manual=null;SetBounds();
    }
    public override void gameWindowSizeChanged(Rectangle oldBounds,Rectangle newBounds)=>Resize();
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect,Game1.graphics.GraphicsDevice.Viewport.Bounds,Color.Black*0.38f);
        if(bindings!=null)bindings.Draw(mod.Canvas(b),view.Pad);
        else if(settings!=null){
            settings.AudioError|=voice?.TakeError()!=null;
            settings.Draw(mod.Canvas(b),view.Pad);
        }else if(manual!=null){
            b.Draw(paper!,new Rectangle(xPositionOnScreen,yPositionOnScreen,width,height),manual.Source,Color.White);
            manual.Draw(mod.Canvas(b));
        }else view.Draw(mod.Canvas(b),voice?.TakeError()!=null);
        drawMouse(b);
    }
    internal static bool Handles(SButton button)=>button is SButton.DPadLeft or SButton.DPadRight or
        SButton.DPadUp or SButton.DPadDown or SButton.ControllerA or SButton.ControllerB or SButton.LeftShoulder or SButton.RightShoulder or SButton.LeftTrigger or SButton.ControllerY or SButton.ControllerX;
    internal static bool LocalKey(SButton button)=>button is SButton.H or SButton.O or SButton.Escape or SButton.Left or SButton.Right
        or SButton.Up or SButton.Down or SButton.Enter or SButton.Space or SButton.Tab or SButton.PageUp or SButton.PageDown;
    public override bool areGamePadControlsImplemented()=>options.ControllerEnabled;
    // SMAPI dispatches physical presses. The game's key callbacks also include emulated stick movement.
    public override void receiveKeyPress(Keys key) { }
    internal void Command(SButton button,IInputHelper? input=null)
    {
        view.Pad=StudyControls.Pad(button);
        if(button is SButton.ControllerB or SButton.Escape){Back();return;}
        if(bindings!=null){
            if(Capturing&&button==SButton.MouseLeft){
                var cursor=Game1.getMousePosition(true);
                if(bindings.Back.Hit(cursor.X,cursor.Y)){Back();return;}
            }
            bindings.Command(button);
            return;
        }
        if(settings!=null){
            if(button is SButton.ControllerX or SButton.O)EditKeys(settings);
            else if(button is SButton.ControllerA or SButton.Enter or SButton.Space)Preview();
            else settings.Move(button);
            return;
        }
        var action=StudyControls.Fixed(button);
        if(manual!=null){
            if(action is StudyAction.Previous or StudyAction.Left)manual.Turn(-1,view.Pad);
            else if(action is StudyAction.Next or StudyAction.Right)manual.Turn(1,view.Pad);
            return;
        }
        if(action is StudyAction.Previous or StudyAction.Next){view.Move(SButton.DPadRight);return;}
        if(action==StudyAction.Slow){Play(true);return;}
        // The legacy speech shortcut can't replace navigation or the settings / manual buttons.
        if(button==options.ReadKey&&!LocalKey(button)&&!Handles(button)){
            Play(input!=null&&(input.IsDown(SButton.LeftControl)||input.IsDown(SButton.RightControl)));
            return;
        }
        switch(button){
            case SButton.ControllerX:case SButton.O:OpenSettings();break;
            case SButton.ControllerY:case SButton.H:OpenBook(view.Pad);break;
            case SButton.ControllerA:case SButton.Enter:Play(false);break;
            case SButton.Space:Play(StudyControls.Shift(input));break;
            default:view.Move(button);break;
        }
    }
    private void Play(bool slow)
    {
        if(voice==null||view.Selected is not Track track)return;
        try{voice.Say(track.English,slow,track.Male);}
        catch(Exception ex){mod.Monitor.Log("Record audio: "+ex.Message,LogLevel.Warn);}
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(mod.CommandHeld)return;
        view.Pad=false;
        if(bindings!=null){
            if(bindings.Back.Hit(x,y))Back();
            else bindings.Click(x,y);
            return;
        }
        if(settings!=null){
            if(settings.Back.Hit(x,y))Back();
            else if(settings.EditKeys.Hit(x,y))EditKeys(settings);
            else if(settings.Preview.Hit(x,y))Preview();
            else settings.Click(x,y);
            return;
        }
        if(manual!=null){
            if(manual.Close.Hit(x,y))Back();
            else if(manual.Previous.Hit(x,y))manual.Turn(-1,false);
            else if(manual.Next.Hit(x,y))manual.Turn(1,false);
            return;
        }
        if(view.Settings.Hit(x,y))OpenSettings();
        else if(view.Book.Hit(x,y))OpenBook(false);
        else if(view.Close.Hit(x,y))Back();
        else if(view.Click(x,y))Play(false);
    }
    public override void receiveRightClick(int x,int y,bool playSound=true)
    {
        if(mod.CommandHeld)return;
        view.Pad=false;Back();
    }
    public override void receiveScrollWheelAction(int direction)
    {
        if(mod.CommandHeld||!scroll.Accept(direction))return;
        view.Pad=false;
        if(bindings!=null){
            if(!Capturing)bindings.Command(direction>0?SButton.Up:SButton.Down);
        }
        else if(settings!=null)settings.Move(direction>0?SButton.Up:SButton.Down);
        else if(manual!=null)manual.Turn(direction>0?-1:1,false);
        else view.Move(direction>0?SButton.DPadUp:SButton.DPadDown);
    }
    protected override void cleanupBeforeExit(){voice?.Stop();base.cleanupBeforeExit();}
}

internal sealed class RecordView
{
    private readonly record struct Row(Track Track,string Count,int CountWidth,string[] Text,int EnglishLines,string Page);
    private readonly List<Row>[] sides={new(),new()};
    private readonly Artwork art;
    private readonly RecordSide? data;
    private readonly bool voice;
    private string keyGuide="",padGuide="";
    internal bool Pad,BookFailed;
    private readonly string date="";
    private int side,index,scale,rowHeight,firstY,guideSize;
    private bool failed;
    internal Area Bounds {get;private set;}
    internal Area Close {get;private set;}
    internal Area Book {get;private set;}
    internal Area Settings {get;private set;}
    private List<Row> Rows=>sides[side];
    private int First=>index/3*3;
    internal Track? Selected=>Rows.Count==0?null:Rows[index].Track;
    internal RecordView(Artwork art,RecordSide? data,bool voice,bool pad)
    {
        this.art=art;this.data=data;this.voice=voice;
        if(data!=null){
            var when=new WorldDate{TotalDays=data.Day};
            date="春夏秋冬"[when.SeasonIndex]+" "+when.DayOfMonth+" 日";
        }
        Pad=pad;
        if(data is {Words.Length:0,Lines.Length:>0})side=1;
    }
    internal void Resize(int width,int height)
    {
        int w=Math.Clamp(width-16,294,792),h=Math.Clamp(height-16,184,536);
        scale=w>=576&&h>=410?2:1;
        int x=(width-w)/2,y=(height-h)/2;
        Bounds=new(x,y,w,h);
        Close=new(x+w-22-18*scale,y+19,18*scale,18*scale);
        Book=new(Close.X-69*scale,Close.Y,64*scale,18*scale);
        Settings=new(Book.X-53*scale,Book.Y,48*scale,Book.H);
        firstY=y+24+42*scale;
        rowHeight=(h-44-60*scale)/3;
        padGuide=voice?"十字键左右切换  十字键上下选择  A 朗读  LT 慢读  B 返回":"十字键左右切换  十字键上下选择  B 返回";
        if(art.Length(padGuide,1)>w-48)padGuide="十字键左右切换 上下选择 A读 LT慢读 B返回";
        keyGuide=voice?"Tab 切换  Enter 朗读  Shift+Space 慢读  Esc 返回":"Tab 切换   Esc 返回";
        if(art.Length(keyGuide,1)>w-48)keyGuide="Tab 切换   Enter 朗读   Esc 返回";
        guideSize=Math.Max(art.Length(padGuide,scale),art.Length(keyGuide,scale))>w-48?1:scale;
        int count=Math.Max(1,(rowHeight-5)/(16*scale));
        Build(sides[0],data?.Words,count);
        Build(sides[1],data?.Lines,count);
        index=Math.Min(index,Math.Max(0,Rows.Count-1));
    }
    // Pre-wrap at creation/resize only. Long lines continue into further selectable rows.
    private void Build(List<Row> target,Track[]? tracks,int count)
    {
        target.Clear();
        if(tracks==null)return;
        foreach(var track in tracks){
            string times=track.Count+" 次";
            int countWidth=art.Length(times,scale);
            int limit=Bounds.W-64-17*scale-countWidth;
            var lines=new List<string>();
            Wrap(track.English,lines,limit);
            int english=lines.Count;
            if(!string.IsNullOrEmpty(track.Chinese))Wrap(track.Chinese,lines,limit);
            for(int start=0;start<lines.Count;start+=count){
                var part=lines.GetRange(start,Math.Min(count,lines.Count-start)).ToArray();
                target.Add(new Row(track,times,countWidth,part,english-start,""));
            }
        }
        if(target.Count>3){
            for(int n=0;n<target.Count;n+=3)
                target[n]=target[n] with {Page=$"{1+n/3}/{(target.Count+2)/3}"};
        }
    }
    private void Wrap(string text,List<string> result,int limit)
    {
        int start=0;
        while(start<text.Length){
            int end=start,pause=-1,used=0;
            while(end<text.Length&&text[end]!='\n'&&(used+=art.Advance(text[end],scale))<=limit){
                if(text[end]==' ')pause=end;
                end++;
            }
            if(end<text.Length&&text[end]!='\n'&&pause>start)end=pause;
            end=Math.Max(start+1,end);
            result.Add(text[start..end].TrimEnd());
            start=end;
            while(start<text.Length&&char.IsWhiteSpace(text[start]))start++;
        }
    }
    internal void Move(SButton button)
    {
        if(button is SButton.DPadLeft or SButton.DPadRight or SButton.Left or SButton.Right or SButton.Tab){side=1-side;index=0;}
        else if(Rows.Count>0)index=(index+(button is SButton.DPadUp or SButton.Up?-1:1)+Rows.Count)%Rows.Count;
    }
    internal bool Click(int x,int y)
    {
        if(x<Bounds.X+20||x>=Bounds.X+Bounds.W-20)return false;
        if(y>=firstY-20*scale&&y<firstY){
            if((x<Bounds.X+Bounds.W/2?0:1)!=side)Move(SButton.DPadRight);
            return false;
        }
        if(y<firstY||y>=firstY+3*rowHeight)return false;
        int pick=First+(y-firstY)/rowHeight;
        if(pick>=Rows.Count)return false;
        index=pick;return true;
    }
    internal void Draw(IBlit b,bool audioError=false)
    {
        failed|=audioError;
        int x=Bounds.X,y=Bounds.Y,w=Bounds.W,s=scale;
        Artwork.Frame(b,x,y,w,Bounds.H);
        string page=Rows.Count>3?Rows[First].Page:"";
        int pageX=Settings.X-(art.Length(page,s)+6*s);
        bool compact=pageX<x+32+art.Length("昨日唱片",s+1);
        int end=art.Text(b,"昨日唱片",x+26,compact?Book.Y+s:y+18,compact?s:s+1);
        if(pageX-end>=64*s)art.Text(b,date,end+9,y+19+3*s,s,0x81512e);
        if(pageX>end)art.Text(b,page,pageX,Book.Y+s,s,0x81512e);
        Artwork.Bar(b,Settings.X,Settings.Y,Settings.W,Settings.H,0xf7b75b);
        art.Text(b,Pad?"X 设置":"O 设置",Settings.X+5*s,Settings.Y+s,s,0x58301f);
        Artwork.Bar(b,Book.X,Book.Y,Book.W,Book.H,0xf7b75b);
        b.Draw(96,0,16,16,Book.X+2*s,Book.Y+s,16*s,16*s,0xffffff);
        art.Text(b,Pad?"Y 手册":"H 手册",Book.X+21*s,Book.Y+s,s,0x58301f);
        Artwork.Bar(b,Close.X,Close.Y,Close.W,Close.H,0xa44329);
        art.Text(b,"X",Close.X+5*s,Close.Y+s,s,0xffedb2);
        int half=(w-44)/2;
        for(int i=0;i<2;i++){
            int left=x+22+i*half,top=firstY-20*s;
            Artwork.Bar(b,left,top,half,20*s,i==side?0x486332:0xf3ad53);
            art.Text(b,i==0?"常查词":"常查句",left+half/2-18*s,top+2*s,s,i==side?0xffeda7:0x69301d);
        }
        if(Rows.Count==0)art.Text(b,"昨天还没有记录",x+w/2-42*s,firstY+rowHeight,s,0x81512e);
        for(int n=First;n<Math.Min(Rows.Count,First+3);n++){
            int top=firstY+(n-First)*rowHeight;
            var row=Rows[n];
            Artwork.Bar(b,x+22,top,w-44,rowHeight-2,n==index?0xfff0b2:0xffdc95);
            if(n==index)Artwork.Bar(b,x+22,top,3*s,rowHeight-2,0x9d412a);
            int mid=top+rowHeight/2;
            if(voice)b.Draw(48,0,9,9,x+24+4*s,mid-5*s,9*s,9*s,0xffffff);
            int lineY=mid-row.Text.Length*8*s;
            for(int j=0;j<row.Text.Length;j++)
                art.Text(b,row.Text[j],x+26+15*s,lineY+j*16*s,s,j<row.EnglishLines?0x51281e:0x8b4721);
            art.Text(b,row.Count,x+w-30-row.CountWidth,mid-8*s,s,0x78421e);
        }
        string guide=BookFailed?"手册不可用":failed?"语音不可用":Pad?padGuide:keyGuide;
        art.Text(b,guide,x+24,y+Bounds.H-20-16*guideSize,guideSize,0x365a2a);
    }
}
