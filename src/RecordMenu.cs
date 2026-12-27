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
        view=new RecordView(art,data,voice!=null,fromPad,mod.Favorites,options);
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
    internal bool FavoriteKey(SButton button)=>settings==null&&manual==null&&view.HasFavorites&&
        (button==view.SaveKey||button==view.UndoKey||options.ControllerEnabled&&button is SButton.RightTrigger or SButton.LeftStick);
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
        if(action is StudyAction.Previous or StudyAction.Next){view.Move(action==StudyAction.Previous?SButton.DPadLeft:SButton.DPadRight);return;}
        if(FavoriteKey(button)){view.ChangeFavorite(button==view.UndoKey||button==SButton.LeftStick);return;}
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
    private const int RowCount=3;
    private static readonly string[] Tabs={"常查词","常查句","收藏词","收藏句"};
    private readonly record struct Row(Track Track,Favorite? Item,int Position,string Count,int CountWidth,
        string[] Text,int EnglishLines,string Page,string Source);
    private readonly List<Row> rows=new();
    private readonly List<Favorite> saved=new();
    private readonly Favorites? favorites;
    private readonly Artwork art;
    private readonly RecordSide? data;
    private readonly bool voice;
    private string keyGuide="",padGuide="";
    internal bool Pad,BookFailed;
    private readonly string date="";
    private int side,index,scale,rowHeight,firstY,guideSize;
    private string status="",title="",page="";
    private int titleSize,pageX;
    private bool failed,remove;
    internal Area Bounds {get;private set;}
    internal Area Close {get;private set;}
    internal Area Book {get;private set;}
    internal Area Settings {get;private set;}
    internal Area FavoriteButton {get;private set;}
    internal Area UndoButton {get;private set;}
    internal readonly SButton SaveKey,UndoKey;
    private readonly string saveText,removeText,undoText;
    internal bool HasFavorites=>favorites!=null;
    private int TabCount=>HasFavorites?Tabs.Length:2;
    private int TabX(int i)=>Bounds.X+22+i*(Bounds.W-44)/TabCount;
    private bool SavedTab=>side>=2;
    private int First=>index/RowCount*RowCount;
    private int Position=>rows.Count==0?0:rows[index].Position;
    internal Track? Selected=>rows.Count==0?null:rows[index].Track;
    internal RecordView(Artwork art,RecordSide? data,bool voice,bool pad,Favorites? favorites=null,ModOptions? options=null)
    {
        this.art=art;this.data=data;this.voice=voice;this.favorites=favorites;
        SaveKey=StudyControls.AlbumKey(options,false);
        UndoKey=StudyControls.AlbumKey(options,true);
        saveText=SaveKey+" 收藏";removeText=SaveKey+" 取消收藏";undoText=UndoKey+" 撤销";
        if(data!=null)date=DateLabel(data.Day);
        Pad=pad;
        if(data is {Words.Length:0,Lines.Length:>0})side=1;
    }
    private static string DateLabel(int day)
    {
        var when=new WorldDate{TotalDays=day};
        return "春夏秋冬"[when.SeasonIndex]+" "+when.DayOfMonth+" 日";
    }
    internal void Resize(int width,int height)
    {
        int w=Math.Clamp(width-16,294,792),h=Math.Clamp(height-16,184,HasFavorites?580:536);
        scale=w>=576&&h>=410?2:1;
        int x=(width-w)/2,y=(height-h)/2;
        Bounds=new(x,y,w,h);
        Close=new(x+w-22-18*scale,y+19,18*scale,18*scale);
        Book=new(Close.X-69*scale,Close.Y,64*scale,18*scale);
        Settings=new(Book.X-53*scale,Book.Y,48*scale,Book.H);
        firstY=y+24+42*scale;
        rowHeight=(h-44-(HasFavorites?82:60)*scale)/RowCount;
        FavoriteButton=new(x+22,firstY+RowCount*rowHeight+scale,76*scale,18*scale);
        UndoButton=new(FavoriteButton.X+80*scale,FavoriteButton.Y,56*scale,18*scale);
        padGuide=voice?"十字键左右切换  十字键上下选择  A 朗读  LT 慢读  B 返回":"十字键左右切换  十字键上下选择  B 返回";
        if(art.Length(padGuide,1)>w-48)padGuide="十字键左右切换 上下选择 A读 LT慢读 B返回";
        keyGuide=voice?"Tab 切换  滚轮选择  Enter 朗读  Shift+Space 慢读  Esc 返回":"Tab 切换  上下或滚轮选择  Esc 返回";
        if(art.Length(keyGuide,1)>w-48)keyGuide="Tab 切换  滚轮选择  Enter 朗读  Esc 返回";
        guideSize=Math.Max(art.Length(padGuide,scale),art.Length(keyGuide,scale))>w-48?1:scale;
        Build(Position);
    }
    private void Open(int tab,int position=0)
    {
        side=tab;
        saved.Clear();
        if(SavedTab){
            foreach(var item in favorites!.Items)
                if(item.IsWord==(side==2))saved.Add(item);
        }
        Build(position);
    }
    // Only wrap three tracks at a time, including after a resize. Continuations
    // point to the same entry so speech and removal never target a fragment.
    private void Build(int position)
    {
        rows.Clear();
        int focus=0;
        var tracks=side==0?data?.Words:data?.Lines;
        int total=SavedTab?saved.Count:tracks?.Length??0;
        if(total==0){Select(0);return;}
        position=Math.Min(position,total-1);
        int first=position/RowCount*RowCount;
        for(int i=first;i<Math.Min(first+RowCount,total);i++){
            if(i==position)focus=rows.Count;
            if(SavedTab){
                var item=saved[i];
                Add(new Track(item.English,item.Chinese,item.Male,1),item,i,$"{i+1}/{total}");
            }else{
                var t=tracks![i];
                var item=HasFavorites?new Favorite(side==0,t.English,t.Chinese,t.Male,data!.Day):null;
                Add(t,item,i,"");
            }
        }
        if(!SavedTab&&rows.Count>RowCount){
            for(int n=0;n<rows.Count;n+=RowCount)
                rows[n]=rows[n] with {Page=$"{1+n/RowCount}/{(rows.Count+RowCount-1)/RowCount}"};
        }
        Select(focus);
    }
    private void Select(int next)
    {
        index=next;
        remove=rows.Count>0&&(SavedTab||favorites?.Contains(rows[index].Item!)==true);
        page=rows.Count==0?"":rows[SavedTab?index:First].Page;
        pageX=Settings.X-art.Length(page,scale)-6*scale;
        title=SavedTab?"我的收藏":"昨日唱片";
        int room=pageX-Bounds.X-32;
        titleSize=art.Length(title,scale+1)<=room?scale+1:scale;
        if(art.Length(title,titleSize)>room)title=SavedTab?"收藏":"昨日";
    }
    private void Add(Track track,Favorite? item,int position,string page)
    {
        int count=Math.Max(1,(rowHeight-5)/(16*scale));
        string times=SavedTab?"":track.Count+" 次";
        int countWidth=art.Length(times,scale);
        int limit=Bounds.W-64-17*scale-countWidth;
        var lines=new List<string>();
        string source="";
        if(SavedTab){
            source=DateLabel(item!.Day);
            if(item.Speaker is {Length:>0} speaker){
                string label=source+"   "+speaker;
                if(art.Length(label,scale)<=Bounds.X+Bounds.W-28-UndoButton.X-62*scale)source=label;
            }
        }
        Wrap(track.English,lines,limit);
        int ipaWidth=art.IpaWidth(item?.Ipa)*scale;
        if(ipaWidth>0&&ipaWidth<=limit){
            if(art.Length(lines[^1],scale)+2*art.Advance(' ',scale)+ipaWidth<=limit)lines[^1]+="  "+item!.Ipa;
            else lines.Add(item!.Ipa!);
        }
        int english=lines.Count;
        if(!string.IsNullOrEmpty(track.Chinese))Wrap(track.Chinese,lines,limit);
        if(item?.Context is {Length:>0} example&&example!=track.English)
            Wrap(example,lines,limit);
        for(int start=0;start<lines.Count;start+=count){
            var part=lines.GetRange(start,Math.Min(count,lines.Count-start)).ToArray();
            rows.Add(new Row(track,item,position,times,countWidth,part,english-start,page,source));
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
        status="";
        if(button is SButton.DPadLeft or SButton.DPadRight or SButton.Left or SButton.Right or SButton.Tab){
            int step=button is SButton.DPadLeft or SButton.Left?-1:1;
            Open((side+step+TabCount)%TabCount);
            return;
        }
        if(rows.Count==0)return;
        int direction=button is SButton.DPadUp or SButton.Up?-1:1;
        int next=index+direction;
        if(SavedTab&&saved.Count>RowCount&&(next<0||next==rows.Count)){
            Build((Position+direction+saved.Count)%saved.Count);
            if(direction<0)Select(rows.Count-1);
        }else Select((next+rows.Count)%rows.Count);
    }
    internal void ChangeFavorite(bool undo)
    {
        if(favorites==null)return;
        if(undo){
            if(!favorites.CanUndo)return;
            status=favorites.Undo();
        }else{
            if(rows.Count==0)return;
            status=favorites.Toggle(rows[index].Item!);
        }
        if(SavedTab)Open(side,Position);
        else Select(index);
    }
    internal bool Click(int x,int y)
    {
        if(x<Bounds.X+20||x>=Bounds.X+Bounds.W-20)return false;
        if(HasFavorites&&(FavoriteButton.Hit(x,y)||UndoButton.Hit(x,y))){
            ChangeFavorite(UndoButton.Hit(x,y));
            return false;
        }
        status="";
        if(y>=firstY-20*scale&&y<firstY){
            int tab=0;
            while(tab+1<TabCount&&x>=TabX(tab+1))tab++;
            if(tab!=side)Open(tab);
            return false;
        }
        if(y<firstY||y>=firstY+RowCount*rowHeight)return false;
        int pick=First+(y-firstY)/rowHeight;
        if(pick>=rows.Count)return false;
        Select(pick);return true;
    }
    internal void Draw(IBlit b,bool audioError=false)
    {
        failed|=audioError;
        int x=Bounds.X,y=Bounds.Y,w=Bounds.W,s=scale;
        Artwork.Frame(b,x,y,w,Bounds.H);
        int end=art.Text(b,title,x+26,titleSize==s?Book.Y+s:y+18,titleSize);
        if(!SavedTab&&pageX-end>=64*s)art.Text(b,date,end+9,y+19+3*s,s,0x81512e);
        if(pageX>end)art.Text(b,page,pageX,Book.Y+s,s,0x81512e);
        Artwork.Bar(b,Settings.X,Settings.Y,Settings.W,Settings.H,0xf7b75b);
        art.Text(b,Pad?"X 设置":"O 设置",Settings.X+5*s,Settings.Y+s,s,0x58301f);
        Artwork.Bar(b,Book.X,Book.Y,Book.W,Book.H,0xf7b75b);
        b.Draw(96,0,16,16,Book.X+2*s,Book.Y+s,16*s,16*s,0xffffff);
        art.Text(b,Pad?"Y 手册":"H 手册",Book.X+21*s,Book.Y+s,s,0x58301f);
        Artwork.Bar(b,Close.X,Close.Y,Close.W,Close.H,0xa44329);
        art.Text(b,"X",Close.X+5*s,Close.Y+s,s,0xffedb2);
        for(int i=0;i<TabCount;i++){
            int left=TabX(i),top=firstY-20*s;
            int tabWidth=TabX(i+1)-left;
            Artwork.Bar(b,left,top,tabWidth,20*s,i==side?0x486332:0xf3ad53);
            art.Text(b,Tabs[i],left+tabWidth/2-18*s,top+2*s,s,i==side?0xffeda7:0x69301d);
        }
        if(rows.Count==0)art.Text(b,SavedTab?"这里还没有收藏":"昨天还没有记录",x+w/2-42*s,firstY+rowHeight,s,0x81512e);
        for(int n=First;n<Math.Min(rows.Count,First+RowCount);n++){
            int top=firstY+(n-First)*rowHeight;
            var row=rows[n];
            bool sameTrack=row.Position==Position;
            Artwork.Bar(b,x+22,top,w-44,rowHeight-2,sameTrack?0xfff0b2:0xffdc95);
            if(n==index)Artwork.Bar(b,x+22,top,3*s,rowHeight-2,0x9d412a);
            int mid=top+rowHeight/2;
            if(voice&&(n==First||rows[n-1].Position!=row.Position))
                b.Draw(48,0,9,9,x+24+4*s,mid-5*s,9*s,9*s,0xffffff);
            int lineY=mid-row.Text.Length*8*s;
            for(int j=0;j<row.Text.Length;j++)
                art.Text(b,row.Text[j],x+26+15*s,lineY+j*16*s,s,j<row.EnglishLines?0x51281e:0x8b4721);
            art.Text(b,row.Count,x+w-30-row.CountWidth,mid-8*s,s,0x78421e);
        }
        if(favorites!=null)DrawFavorites(b);
        string guide=BookFailed?"手册不可用":failed?"语音不可用":Pad?padGuide:keyGuide;
        art.Text(b,guide,x+24,y+Bounds.H-20-16*guideSize,guideSize,0x365a2a);
    }
    private void DrawFavorites(IBlit b)
    {
        int s=scale,y=FavoriteButton.Y+s;
        if(rows.Count>0&&!favorites!.ReadOnly){
            Artwork.Bar(b,FavoriteButton.X,FavoriteButton.Y,FavoriteButton.W,FavoriteButton.H,remove?0xf3ad53:0x486332);
            string label=remove?(Pad?"RT 取消收藏":removeText):(Pad?"RT 收藏":saveText);
            art.Text(b,label,FavoriteButton.X+(remove?5:15)*s,y,s,remove?0x69301d:0xffeda7);
        }
        if(favorites!.CanUndo){
            Artwork.Bar(b,UndoButton.X,UndoButton.Y,UndoButton.W,UndoButton.H,0xf7b75b);
            art.Text(b,Pad?"L3 撤销":undoText,UndoButton.X+6*s,y,s,0x58301f);
        }
        string message=status.Length==0&&rows.Count>0?rows[index].Source:status;
        art.Text(b,favorites.ReadOnly?"收藏只读":message,UndoButton.X+62*s,y,s,0x81512e);
    }
}
