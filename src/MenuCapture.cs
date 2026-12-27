using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace DewWords;

// SMAPI exposes the menu draw interval, but not the text actually drawn in it.
// Observe the two font APIs without changing arguments, results or input.
internal sealed class MenuCapture
{
    private const int MaxBlocks=80, MaxBlockLength=4096, MaxChars=8192;
    [ThreadStatic] private static MenuCapture? active;
    private static bool installed;
    private static readonly AccessTools.FieldRef<SpriteBatch,RasterizerState>? BatchState=FindBatchState();
    private SpriteBatch? batch;
    private int width,height,chars,tooltipDepth,tip;
    private IClickableMenu? menu;
    private string? price;
    internal int TipLeft {get;private set;}
    internal bool TipDrawn {get;private set;}
    private bool probing,waitingForChild,englishOnly;
    internal List<MenuField> Lines {get;}=new();
    internal bool HasText {get;private set;}

    // Deferred batches don't apply their rasterizer to the device until End.
    // Bind once, read only. Keep device clipping on other MonoGame versions.
    private static AccessTools.FieldRef<SpriteBatch,RasterizerState>? FindBatchState()
    {
        try{return AccessTools.FieldRefAccess<SpriteBatch,RasterizerState>("_rasterizerState");}
        catch(Exception){return null;}
    }

    internal static void Install(string id,Action<string> warn)
    {
        if(installed)return;
        var harmony=new Harmony(id+".MenuCapture");
        static HarmonyMethod Hook(string name)=>new(typeof(MenuCapture),name);
        try
        {
            harmony.Patch(typeof(SpriteText).GetMethod(nameof(SpriteText.drawString))!,Hook(nameof(PixelText)));
            // The scalar-scale overloads forward to Vector2, the short overloads draw directly.
            foreach(var method in typeof(SpriteBatch).GetMethods())
            {
                if(method.Name!=nameof(SpriteBatch.DrawString))continue;
                var p=method.GetParameters();
                if(p.Length==4)harmony.Patch(method,Hook(nameof(PlainText)));
                else if(p.Length==9&&p[6].ParameterType==typeof(Vector2))
                    harmony.Patch(method,Hook(nameof(ScaledText)));
            }
            // Item and crafting tooltips pass through the StringBuilder overload.
            foreach(var method in typeof(IClickableMenu).GetMethods())
                if(method.Name==nameof(IClickableMenu.drawHoverText)&&method.GetParameters()[1].ParameterType==typeof(StringBuilder))
                    harmony.Patch(method,Hook(nameof(EnterTip)),Hook(nameof(ExitTip)));
            installed=true;
        }
        catch
        {
            harmony.UnpatchAll(harmony.Id);
            throw;
        }
        if(BatchState==null)warn("Using device clipping. Some menus with multiple drawing regions may miss text.");
        // SMAPI brackets the entire menu stack. Skip underlying blueprints
        // until the visible child starts drawing. Isolate optional hooks.
        foreach(var type in new[]{typeof(BuildingPaintMenu),typeof(BuildingSkinMenu)}){
            try{harmony.Patch(AccessTools.DeclaredMethod(type,"draw",new[]{typeof(SpriteBatch)}),Hook(nameof(EnterChild)));}
            catch(Exception ex){warn($"Lookup in {type.Name} unavailable: {ex.Message}");}
        }
    }

    internal void Begin(SpriteBatch batch,int width,int height,IClickableMenu? parent=null,bool englishOnly=false)
    {
        active?.End();
        Clear();
        if(batch==null||width<=0||height<=0)return;
        menu=MenuSection.VisiblePage(parent);
        waitingForChild=parent is BuildingPaintMenu or BuildingSkinMenu&&parent.GetParentMenu()!=null;
        this.batch=batch;
        this.width=width;
        this.height=height;
        this.englishOnly=englishOnly;
        active=this;
    }

    internal void Probe(SpriteBatch batch,int width,int height,IClickableMenu? parent=null,bool englishOnly=false)
    {
        // An explicit lookup takes precedence over a passive hint on the same screen.
        if(active!=null&&!active.probing){
            if(active!=this)Clear();
            return;
        }
        Begin(batch,width,height,englishOnly||parent is BuildingPaintMenu or BuildingSkinMenu?parent:null,englishOnly);
        probing=active==this;
    }

    internal void End()
    {
        if(active!=this)return;
        active=null;
        batch=null;
        probing=waitingForChild=false;
        menu=null;
        price=null;
        tip=tooltipDepth=0;
    }

    internal void Clear()
    {
        End();
        Lines.Clear();
        TipLeft=0;
        TipDrawn=false;
        HasText=false;
        chars=0;
    }

    private static void EnterChild(IClickableMenu __instance)
    {
        if(active is {waitingForChild:true} c&&c.menu==__instance)c.waitingForChild=false;
    }

    private static void EnterTip(SpriteBatch b,Item? hoveredItem)
    {
        if(active is not { } c||c.batch!=b)return;
        if(c.menu is Toolbar bar&&c.tooltipDepth==0&&
            (hoveredItem==null||!ReferenceEquals(hoveredItem,bar.hoverItem)))return;
        if(c.tooltipDepth++==0)c.tip++;
    }

    private static void ExitTip(SpriteBatch b,int moneyAmountToDisplayAtBottom)
    {
        if(active is not { } c||c.batch!=b||c.tooltipDepth==0)return;
        c.tooltipDepth--;
        if(c.tooltipDepth>0||c.menu is not Toolbar)return;
        c.TipDrawn=true;
        // The game may add a price inside drawHoverText. Keep it only if the
        // number actually appeared next to the coin, never infer a sell price.
        if(c.Lines.Count is >0 and <MaxBlocks&&c.price!=null&&c.chars+c.price.Length+1<=MaxChars&&
            int.TryParse(c.price,out int amount)&&amount==moneyAmountToDisplayAtBottom)
            c.Lines.Add(new(c.price+"g",c.Lines[0].Section));
        c.End();
    }

    private static void PixelText(SpriteBatch b,string s,int x,int y,int characterPosition,float alpha,bool junimoText,Color? color)
    {
        if(active is { } c&&c.batch==b&&alpha>0&&!junimoText&&color?.A!=0)
            c.Read(s,x,y,null,Vector2.One,characterPosition);
    }

    private static void PlainText(SpriteBatch __instance,SpriteFont spriteFont,object text,Vector2 position,Color color)
    {
        if(active is { } c&&c.batch==__instance&&color.A!=0&&spriteFont!=null)
            c.Read(text,position.X,position.Y,spriteFont,Vector2.One,MaxBlockLength);
    }

    private static void ScaledText(SpriteBatch __instance,SpriteFont spriteFont,object text,Vector2 position,Color color,Vector2 origin,Vector2 scale)
    {
        if(active is { } c&&c.batch==__instance&&color.A!=0&&spriteFont!=null)
            c.Read(text,position.X-origin.X*scale.X,position.Y-origin.Y*scale.Y,spriteFont,scale,MaxBlockLength);
    }

    private Rectangle VisibleArea()
    {
        var device=batch!.GraphicsDevice;
        if(device==null||(BatchState==null?device.RasterizerState:BatchState(batch))?.ScissorTestEnable!=true)
            return new(0,0,width,height);
        var view=device.Viewport;
        var clip=Rectangle.Intersect(view.Bounds,device.ScissorRectangle);
        if(view.Width<=0||view.Height<=0)return Rectangle.Empty;
        return new((clip.X-view.X)*width/view.Width,(clip.Y-view.Y)*height/view.Height,
            clip.Width*width/view.Width,clip.Height*height/view.Height);
    }

    private void Read(object source,float x,float y,SpriteFont? font,Vector2 scale,int count)
    {
        if(waitingForChild||menu is Toolbar&&tooltipDepth==0||count<=0||!float.IsFinite(x)||!float.IsFinite(y)||!(scale.X>0&&scale.Y>0))return;
        try
        {
            var clip=VisibleArea();
            if(clip.Width<=0||clip.Height<=0||x>=clip.Right||y>=clip.Bottom)return;
            int limit=Math.Min(count,MaxBlockLength);
            float row=font==null?18*SpriteText.FontPixelZoom:font.LineSpacing*scale.Y;
            if(!(row>0))return;
            if(probing)
            {
                // Don't measure partly obscured labels to provide a hint.
                if(x>=clip.Left&&(englishOnly?VisibleEnglish(source,limit,font==null,y,row,clip)
                                             :VisibleWord(source,limit,font==null,y,row,clip)))
                {
                    HasText=true;
                    End();
                }
                return;
            }
            string text=source switch
            {
                string s=>s.Length<=limit?s:s[..limit],
                StringBuilder b=>b.ToString(0,Math.Min(b.Length,limit)),
                _=>string.Empty
            };
            if(text.Length==0)return;
            if(font==null)text=text.Replace('^','\n');
            if(x<clip.Left)
            {
                float length=font==null?SpriteText.getWidthOfString(text):font.MeasureString(text).X*scale.X;
                if(x+length<=clip.Left)return;
            }
            var range=VisibleRange(text,false,ref y,row,clip);
            if(menu is Toolbar&&font!=null&&int.TryParse(text.AsSpan()[range],out int value)&&value>=0){
                price=text[range].Trim();
                return;
            }
            if(englishOnly&&!ReliableEnglish(text.AsSpan()[range]))return;
            Add(text[range].Replace("\r","").Trim(),x,y,font==null);
        }
        catch(Exception)
        {
            // A changed or disposed graphics resource must never interrupt the native draw.
            End();
        }
    }

    // Apply the same scissor boundaries to the passive hint and the captured text.
    private static Range VisibleRange(ReadOnlySpan<char> text,bool pixel,ref float y,float row,Rectangle clip)
    {
        int start=0;
        char split=pixel?'^':'\n';
        while(y+row<=clip.Top){
            int next=text[start..].IndexOfAny('\n',split);
            if(next<0)return 0..0;
            start+=next+1;
            y+=row;
        }
        int end=start;
        for(float top=y;top<clip.Bottom&&end<text.Length;top+=row){
            int next=text[end..].IndexOfAny('\n',split);
            if(next<0)return start..text.Length;
            end+=next+1;
        }
        return start..end;
    }

    private bool VisibleEnglish(object source,int limit,bool pixel,float y,float row,Rectangle clip)
    {
        if(source is string s){
            var text=s.AsSpan(0,Math.Min(limit,s.Length));
            return ReliableEnglish(text[VisibleRange(text,pixel,ref y,row,clip)]);
        }
        if(source is not StringBuilder b)return false;
        // Bounded by MaxBlockLength. Never materialize a tooltip just to show a hint.
        Span<char> buffer=stackalloc char[Math.Min(limit,b.Length)];
        b.CopyTo(0,buffer,buffer.Length);
        return ReliableEnglish(buffer[VisibleRange(buffer,pixel,ref y,row,clip)]);
    }

    // In a Chinese UI a name, key legend or embedded English label isn't enough.
    // Check the whole visible block, even when the first line already looks English.
    private bool ReliableEnglish(ReadOnlySpan<char> text)
    {
        text=text.Trim();
        if(text.Length<4||text.StartsWith(@"Strings\",StringComparison.OrdinalIgnoreCase)||
           text.StartsWith("Strings/",StringComparison.OrdinalIgnoreCase))return false;
        int letters=0,words=0,run=0;
        bool number=false;
        foreach(char ch in text){
            if(IsLetter(ch)){
                letters++;
                if(++run==2)words++;
                continue;
            }
            if(ch>127&&ch is not ('‘' or '’' or '“' or '”' or '…' or '–' or '—')&&!char.IsWhiteSpace(ch))return false;
            if(ch is >= '0' and <= '9')number=true;
            if(ch is not ('-' or '\'' or '’'))run=0;
        }
        // An isolated label (e.g. "Save") is useful in a mod's own menu. On
        // vanilla screens keep the stricter rule so names don't claim Q/R3.
        if(words<2||letters<6){
            if(words!=1||letters<4||number||menu==null||menu.GetType().Assembly==typeof(IClickableMenu).Assembly)return false;
        }
        if(number&&(text.StartsWith("Day ",StringComparison.OrdinalIgnoreCase)||
                    text.Contains("Year ",StringComparison.OrdinalIgnoreCase)))return false;
        var player=Game1.player;
        return !text.Equals(player?.Name,StringComparison.OrdinalIgnoreCase)&&
               !text.Equals(player?.farmName?.Value,StringComparison.OrdinalIgnoreCase);
    }

    private static bool VisibleWord(object source,int limit,bool pixel,float y,float row,Rectangle clip)
    {
        // Inspect a short prefix in place. A single controller glyph or price suffix isn't a word.
        const int prefix=128;
        var s=source as string;
        var b=source as StringBuilder;
        int count=Math.Min(limit,Math.Min(prefix,s?.Length??b?.Length??0));
        if(count<2||s!=null&&OfficialText.HasPrefix(s,@"Strings\",StringComparison.OrdinalIgnoreCase))return false;
        bool previous=false;
        for(int i=0;i<count;i++)
        {
            char ch=s!=null?s[i]:b![i];
            if(ch=='\n'||pixel&&ch=='^'){
                y+=row;
                if(y>=clip.Bottom)return false;
            }
            bool letter=y+row>clip.Top&&IsLetter(ch);
            if(previous&&letter)return true;
            previous=letter;
        }
        return false;
    }

    private void Add(string text,float x,float y,bool pixel)
    {
        if(!HasEnglish(text)||OfficialText.HasPrefix(text,@"Strings\",StringComparison.OrdinalIgnoreCase))return;
        if(menu is Toolbar&&Lines.Count==0)TipLeft=(int)x-16;
        var section=MenuSection.Identify(menu,text,x,y,pixel,tooltipDepth>0?tip:0);
        // Keep drawing order within a section. Drop shadow copies only in that
        // section: a selected item's name and two equal deadlines are meaningful.
        const int shadowOffset=8;
        int at=0;
        while(at<Lines.Count&&Lines[at].Section.Order<=section.Order){
            var field=Lines[at];
            if(field.Section==section&&Math.Abs(field.Top-y)<=shadowOffset&&field.Text==text)return;
            at++;
        }
        while(chars+text.Length>MaxChars||Lines.Count>=MaxBlocks){
            if(!section.IsTip||Lines.Count==0||Lines[^1].Section.IsTip)return;
            chars-=Lines[^1].Text.Length;
            Lines.RemoveAt(Lines.Count-1);
        }
        Lines.Insert(at,new(text,section,y));
        chars+=text.Length;
    }

    private static bool HasEnglish(string text)
    {
        for(int i=0;i<text.Length;i++)
            if(IsLetter(text[i])&&!Page.GoldSuffix(text,i))return true;
        return false;
    }

    private static bool IsLetter(char ch)=>ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
}
