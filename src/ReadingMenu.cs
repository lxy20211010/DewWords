using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// The native menu stays underneath this child. Work with an immutable snapshot
// so selecting a word never moves an item or advances the quest/dialogue.
internal sealed class ReadingMenu:IClickableMenu,IMetrics
{
    private readonly ModEntry mod;
    private readonly Artwork art;
    private readonly Lexicon lex;
    private readonly ModOptions options;
    private readonly Voice voice;
    private readonly MenuTranslation translation;
    private readonly ListeningDay? today;
    private readonly Favorites? favorites;
    private readonly ToolbarPreview? toolbar;
    private FavoriteButton? wordStar;
    private readonly record struct Block(int Start,int Count,string Display);
    private readonly MenuField[] source;
    private string? original;
    private readonly int[] offsets;
    private readonly List<Block> blocks=new();
    private string[] rows=Array.Empty<string>();
    private int capacity,readerHeight;
    private Page page=null!;
    private readonly Selection selection=new();
    private int block,first,shown,scale,sw,sh;
    private bool pad;
    private StudyBar? bar;
    private const string PadBack="B 返回";
    private string heading="",guide="",prevLabel="",nextLabel="";
    private int headingX,guideSize,backX;
    private int mouseX=int.MinValue,mouseY;
    private MenuScroll scroll;
    private Area previous,next,close,up,down;
    private Artwork.Layout bubble;
    private TranslationPanel? caption;
    private const int Inset=24;
    private int Top=>yPositionOnScreen+22+20*scale;
    public int Height=>18*scale;
    internal ReadingMenu(ModEntry mod,Artwork art,Lexicon lex,Voice voice,ModOptions options,
        MenuTranslation translation,ListeningDay? today,MenuCapture capture,bool pad,Favorites? favorites=null,ToolbarPreview? toolbar=null)
    {
        this.mod=mod;this.art=art;this.lex=lex;this.voice=voice;this.options=options;
        this.translation=translation;this.today=today;this.pad=pad;
        this.favorites=today==null?null:favorites;
        this.toolbar=toolbar;
        source=capture.Lines.ToArray();
        offsets=new int[source.Length];
        Resize();
    }
    public float Step(string text,int i)=>art.Advance(text[i],scale);
    public bool Wrap(string text,int i,int x,int w)=>false;
    private void Resize()
    {
        if(sw==Game1.uiViewport.Width&&sh==Game1.uiViewport.Height)return;
        // Remember the word relative to its source field across page splits and merges.
        var (field,position)=SelectedField();
        sw=Math.Max(310,Game1.uiViewport.Width);sh=Math.Max(200,Game1.uiViewport.Height);
        readerHeight=sh-(toolbar?.Resize(sw,sh)??0);
        scale=sw>=640&&readerHeight>=480?2:1;
        width=Math.Min(sw-20,900);
        bar=null;
        xPositionOnScreen=(sw-width)/2;
        // Leave room above the reader for the word bubble and translation.
        capacity=Math.Max(1,(readerHeight-(scale==2?336:226))/Height);
        Reflow(field);
        Build(offsets[field]+position);
    }
    private (int Field,int Offset) SelectedField()
    {
        if(blocks.Count==0)return (0,0);
        var current=blocks[block];
        int field=current.Start;
        if(!selection.Active)return (field,0);
        int position=page.Marks[selection.Index].Start;
        while(field+1<current.Start+current.Count&&offsets[field+1]<=position)field++;
        return (field,position-offsets[field]);
    }
    private int SourcePosition(int field,int offset)=>
        FavoriteSentence.SourcePosition(page.Text.AsSpan(offsets[field]),offset,source[field].Text);

    // Keep a short list or a complete card together, even if it must scroll.
    // Only unstructured text flows across pages according to available space.
    private void Reflow(int anchor)
    {
        blocks.Clear();
        var wrapped=new string[source.Length];
        var lines=new List<string>();
        int start=0,used=0,chars=0;
        for(int i=0;i<source.Length;i++){
            lines.Clear();
            var (text,section,_)=source[i];
            WrapRows(section.DisplayText(text),lines);
            bool full=chars+text.Length>ListeningDay.TextLimit||!section.Whole&&used+lines.Count>capacity;
            if(i>start&&(source[start].Section!=section||full)){
                Finish(i);
                start=i;
                used=chars=0;
            }
            offsets[i]=i==start?0:offsets[i-1]+wrapped[i-1].Length+1;
            chars+=text.Length+1;
            wrapped[i]=string.Join('\n',lines);
            used+=lines.Count;
        }
        Finish(source.Length);

        void Finish(int end){
            if(start<=anchor)block=blocks.Count;
            // A hard boundary prevents unrelated labels forming dictionary phrases.
            blocks.Add(new(start,end-start,string.Join('^',wrapped,start,end-start)));
        }
    }

    private void WrapRows(string text,List<string> lines)
    {
        int limit=width-2*Inset;
        foreach(string line in text.Split('\n')){
            int start=0,last=-1,used=0;
            for(int i=0;i<line.Length;i++){
                if(line[i]==' ')last=i;
                int advance=art.Advance(line[i],scale);
                if(used+advance>limit&&i>start){
                    int end=last>start?last:i;
                    lines.Add(line[start..end]);
                    start=end==last?end+1:end;
                    i=start-1;last=-1;used=0;continue;
                }
                used+=advance;
            }
            lines.Add(line[start..]);
        }
    }

    private void Build(int position=0)
    {
        today?.NewPage();
        string display=blocks[block].Display;
        rows=display.Split('\n','^');
        shown=Math.Min(Math.Max(2,rows.Length),capacity);
        height=44+40*scale+shown*Height;
        yPositionOnScreen=readerHeight-height-Math.Clamp((readerHeight-height-205)/2,8,readerHeight/4);
        close=new(xPositionOnScreen+width-36*scale-12,yPositionOnScreen+8,36*scale,26*scale);
        down=new(close.X-24*scale,close.Y,24*scale,20*scale);
        up=down with{X=down.X-down.W};
        page=new Page(display,xPositionOnScreen+Inset,Top,width-2*Inset,this,lex,menuLabels:true);
        original=null;
        heading=source[blocks[block].Start].Section.Title??"谷语";
        if(blocks.Count>1)heading+="   "+(block+1)+" / "+blocks.Count;
        headingX=(sw-art.Length(heading,scale))/2;
        first=0;
        caption=null;
        int index=page.Marks.Count>0?0:-1;
        for(int i=1;i<page.Marks.Count&&page.Marks[i].Start<=position;i++)
            if(page.Visible(i,int.MaxValue))index=i;
        selection.Set(index);
        LayoutControls();
        Place();
    }
    private string Key(StudyAction action)=>StudyControls.Label(options.Bindings,pad,action);
    private void LayoutControls()
    {
        if(pad){
            int available=width-64-art.Length(PadBack,1);
            guide=art.PadGuide(available,options.VoiceEnabled,true,options.Bindings);
            guideSize=scale==2&&art.Length(guide,2)+art.Length(PadBack,2)+64<=width?2:1;
            backX=xPositionOnScreen+width-Inset-art.Length(PadBack,guideSize);
        }else{
            bar??=new StudyBar(art,options.Bindings,options.VoiceEnabled,sw,scale);
            bar.Footer(Top+shown*Height+(scale==1?6:2));
        }
        if(blocks.Count<=1)return;
        // Keep navigation in the header so the word controls stay legible.
        string prev=Key(StudyAction.Previous),following=Key(StudyAction.Next);
        prevLabel=prev+" 上一页";
        nextLabel=following+" 下一页";
        int StepWidth()=>Math.Max(art.Length(prevLabel,scale),art.Length(nextLabel,scale))+12*scale;
        int room=(headingX-xPositionOnScreen-Inset)/2;
        int step=StepWidth();
        if(step>room){
            prevLabel=pad?prev+" <":prev;
            nextLabel=pad?"> "+following:following;
            step=StepWidth();
            if(step>room){prevLabel="<";nextLabel=">";step=Math.Min(room,36*scale);}
        }
        previous=new(xPositionOnScreen+14,yPositionOnScreen+8,step,26*scale);
        next=previous with{X=previous.X+step};
    }
    private void Place()
    {
        wordStar=null;
        if(!selection.Active){bubble=default;return;}
        var anchor=page.Anchor(selection.Focus);
        int row=(anchor.Y-Top)/Height;
        first=Math.Clamp(first,Math.Max(0,row-shown+1),row);
        string key=options.VoiceEnabled?Key(StudyAction.Word):"";
        var entry=page.Lookup(selection.Index);
        if(favorites!=null)wordStar=FavoriteButton.Word(favorites,today!.Day,entry);
        bubble=art.Place(entry,anchor with{Y=anchor.Y-first*Height},sw,pad?readerHeight:bar!.Y,yPositionOnScreen,key,
            favorite:wordStar,favoriteKey:wordStar==null?"":Key(StudyAction.Favorite));
    }
    private void Select(int index)
    {
        caption=null;
        if(index!=selection.Index)today?.Focus(index,Environment.TickCount64);
        selection.Set(index);
        Place();
    }
    private void Turn(int direction)
    {
        if(blocks.Count==1)return;
        voice.Stop();
        block=(block+direction+blocks.Count)%blocks.Count;
        Build();
    }
    private string Original
    {
        get{
            if(original!=null)return original;
            var current=blocks[block];
            if(current.Count==1)return original=source[current.Start].Text;
            var text=new System.Text.StringBuilder(source[current.Start].Text);
            for(int i=1;i<current.Count;i++)text.Append('\n').Append(source[current.Start+i].Text);
            return original=text.ToString();
        }
    }
    private void Translate()
    {
        if(caption!=null){if(!caption.Next())caption=null;return;}
        var current=blocks[block];
        var lines=new List<string>(current.Count);
        var (field,offset)=SelectedField();
        FavoriteButton? star=null;
        bool found=false,partial=false,fromMod=false;
        int description=translation.Mods.Ready?.ItemDescription(source.AsSpan(current.Start,current.Count))??-1;
        for(int i=current.Start;i<current.Start+current.Count;i++){
            var (part,section,_)=source[i];
            bool sveItem=description>0&&(i==current.Start||i==current.Start+description);
            string? text=translation.Resolve(part,GetParentMenu(),out bool modLine,section.IsTip,sveItem);
            fromMod|=modLine;
            if(text==null&&section.IsTip&&i>current.Start&&source[current.Start].Section==section)
                text=translation.ItemDescription(source[current.Start].Text,part);
            if(i==field&&wordStar!=null)
                star=FavoriteButton.Sentence(favorites,today!.Day,FavoriteSentence.Select(part,SourcePosition(field,offset),text));
            found|=text!=null;
            partial|=text==null;
            lines.Add(text??part);
        }
        string? result=found?string.Join('\n',lines):null;
        today?.Line(Original,result,false);
        if(found&&partial)result="部分文字暂无译文，保留英文\n"+result;
        caption=new TranslationPanel(art,result??MenuTranslation.Gloss(page),sw,readerHeight,yPositionOnScreen,pad,Key(StudyAction.Translate),
            favorite:star,favoriteKey:Key(StudyAction.Favorite),fromMod:fromMod);
    }
    private void ToggleFavorite()
    {
        if(caption!=null){caption.Favorite?.Toggle();return;}
        if(wordStar==null)return;
        var (field,offset)=SelectedField();
        var line=FavoriteSentence.Select(source[field].Text,SourcePosition(field,offset),null);
        wordStar.Toggle(line.English);
    }
    private void Speak(StudyAction action)
    {
        if(!options.VoiceEnabled||page.Marks.Count==0)return;
        int index=selection.SpeechIndex(action);
        bool slow=action==StudyAction.Slow;
        if(index<0){
            voice.Say(page.VoiceText,slow);
            today?.Line(Original,null,false);
        }else{
            var word=page.Lookup(index);
            voice.Say(word.Head,slow);
            today?.Word(word,false);
        }
    }

    private void SetInput(bool controller)
    {
        if(pad==controller)return;
        pad=controller;
        caption?.SetInput(art,pad,Key(StudyAction.Translate),favoriteKey:Key(StudyAction.Favorite));
        LayoutControls();
        Place();
    }
    internal void Command(StudyAction action,bool controller)
    {
        if(action is StudyAction.None or StudyAction.Block)return;
        selection.CancelHover();
        if(action==StudyAction.Toggle){exitThisMenu(false);return;}
        SetInput(controller);
        switch(action){
            case StudyAction.Back:Back();break;
            case StudyAction.Translate:Translate();break;
            case StudyAction.Favorite:ToggleFavorite();break;
            case StudyAction.Slow:case StudyAction.Word:case StudyAction.Page:Speak(action);break;
            case StudyAction.Previous:Turn(-1);break;
            case StudyAction.Next:Turn(1);break;
            default:
                if(selection.Move(action,page,int.MaxValue)){
                    caption=null;
                    today?.Focus(selection.Index,Environment.TickCount64);
                    Place();
                }
                break;
        }
    }
    private void Back(){if(caption!=null)caption=null;else exitThisMenu(false);}
    public override void gameWindowSizeChanged(Rectangle oldBounds,Rectangle newBounds)=>Resize();
    public override bool areGamePadControlsImplemented()=>options.ControllerEnabled;
    // MenuLookup.Input already routes the physical keys. Ignore the game's gamepad-to-key echoes.
    public override void receiveKeyPress(Keys key) { }
    public override void receiveScrollWheelAction(int direction)
    {
        // Game1 also sends +/-1 for a tilted right stick, including an R3 press.
        if(direction is >=-1 and <=1||mod.CommandHeld||!scroll.Accept(direction))return;
        Command(direction>0?StudyAction.Previous:StudyAction.Next,false);
    }
    public override void receiveRightClick(int x,int y,bool playSound=true) { }
    public override void receiveLeftClick(int x,int y,bool playSound=true) { }
    private int Hit(int x,int y)=>y>=Top&&y<Top+shown*Height?page.Hit(x,y+first*Height,int.MaxValue):-1;
    public override void performHoverAction(int x,int y)
    {
        // The menu reports a stationary cursor every frame, even after a keyboard move.
        if(x!=mouseX||y!=mouseY){
            mouseX=x;mouseY=y;
            if(!pad&&caption==null)
                selection.Point(bubble.Contains(x,y)?-1:Hit(x,y),Environment.TickCount64);
        }
        int n=selection.Hovered;
        if(n>=0)Select(n);
    }
    // Move to a word just beyond this window. The wheel keeps its page-turn
    // meaning, and the same selection drives the bubble and the controller.
    private void Scroll(bool forward)
    {
        SetInput(false);
        int row=forward?first+shown:first-1;
        for(int i=selection.Index;i>=0&&i<page.Marks.Count;i+=forward?1:-1){
            int at=(page.Marks[i].Box.Y-Top)/Height;
            if((forward?at<row:at>row)||!page.Visible(i,int.MaxValue))continue;
            first=Math.Clamp(forward?at:at-shown+1,0,rows.Length-shown);
            Select(i);
            break;
        }
    }

    // Physical mouse presses arrive once through SMAPI. Keep the visible chrome
    // clickable even when the player binds left-click to a different study action.
    internal void Pointer(SButton button,StudyAction action,int x,int y)
    {
        if(toolbar?.Bounds.Hit(x,y)==true)return;
        var clicked=StudyBar.Click(button,action,x,y,pad?null:bar,bubble,wordStar,caption);
        if(clicked!=StudyAction.None){Command(clicked,false);return;}
        if(button==SButton.MouseLeft){
            if(close.Hit(x,y)){exitThisMenu(false);return;}
            if(first>0&&up.Hit(x,y)){Scroll(false);return;}
            if(first+shown<rows.Length&&down.Hit(x,y)){Scroll(true);return;}
            if(blocks.Count>1&&previous.Hit(x,y)){Command(StudyAction.Previous,false);return;}
            if(blocks.Count>1&&next.Hit(x,y)){Command(StudyAction.Next,false);return;}
        }
        if(action==StudyAction.Word||action==StudyAction.Favorite&&caption==null){
            int n=Hit(x,y);
            if(n<0)return;
            Select(n);
        }
        Command(action,false);
    }
    protected override void cleanupBeforeExit(){today?.NewPage();voice.Stop();}
    public override void draw(SpriteBatch b)
    {
        if(Game1.uiViewport.Width<310||Game1.uiViewport.Height<200)return;
        if(sw!=Game1.uiViewport.Width||sh!=Game1.uiViewport.Height)Resize();
        b.Draw(Game1.fadeToBlackRect,new Rectangle(0,0,sw,sh),Color.Black*0.48f);
        var canvas=mod.Canvas(b);
        toolbar?.Draw(b,canvas,mod.Monitor);
        DrawContent(canvas);
        drawMouse(b);
    }
    private void DrawArrow(IBlit canvas,Area button,int direction)
    {
        int x=button.X+button.W/2,y=button.Y+button.H/2;
        for(int i=0;i<5;i++)
            Artwork.Bar(canvas,x-(i+1)*scale,y+(i-2)*direction*scale,(i+1)*2*scale,scale,0x8B4721);
    }
    private void DrawPageButton(IBlit canvas,Area bounds,string label,int y)
    {
        if(pad)art.Text(canvas,label,bounds.X+5*scale,y,scale);
        else StudyBar.DrawButton(canvas,art,label,new Area(bounds.X+2,y-3,bounds.W-4,16*scale+6),
            5*scale-2,scale,0x8B4721,bounds.Hit(mouseX,mouseY));
    }
    internal void DrawContent(IBlit canvas)
    {
        Artwork.Frame(canvas,xPositionOnScreen,yPositionOnScreen,width,height);
        int x=xPositionOnScreen+Inset,y=yPositionOnScreen+16;
        if(blocks.Count>1){
            DrawPageButton(canvas,previous,prevLabel,y);
            DrawPageButton(canvas,next,nextLabel,y);
            int right=shown<rows.Length?up.X:close.X;
            if(!pad&&right-56*scale>sw-headingX)art.Text(canvas,"滚轮翻页",right-56*scale,y,scale,0x8B4721);
        }
        if(first>0)DrawArrow(canvas,up,1);
        if(first+shown<rows.Length)DrawArrow(canvas,down,-1);
        art.Text(canvas,"X",close.X+14*scale,y,scale,0x973e24);
        art.Text(canvas,heading,headingX,y,scale,0x365A2A);
        Artwork.Bar(canvas,x,Top-5,width-2*Inset,2,0xC27D38);
        for(int i=0;i<shown&&first+i<rows.Length;i++)art.Text(canvas,rows[first+i],x,Top+i*Height,scale);
        if(pad){
            int footer=Top+shown*Height+2;
            art.Text(canvas,guide,x,footer,guideSize,0x365A2A);
            art.Text(canvas,PadBack,backX,footer,guideSize,0x8B4721);
        }else bar!.Draw(canvas,art,mouseX,mouseY);
        if(page.Marks.Count>0&&(caption==null||caption.Favorite!=null)){
            var word=page.Lookup(selection.Index);
            for(int i=selection.Index;i<=word.Last;i++){
                var r=page.Marks[i].Box;
                int sy=r.Y-first*Height;
                if(sy>=Top&&sy<Top+shown*Height)Artwork.Underline(canvas,r with{Y=sy});
            }
            if(caption==null){
                art.Bubble(canvas,word,bubble,wordStar,pad?-1:mouseX,mouseY);
                if(today is {Waiting:true})today.Observe(page,selection.Index,Environment.TickCount64,false);
            }
        }
        caption?.Draw(canvas,art,!pad,mouseX,mouseY);
    }
}
