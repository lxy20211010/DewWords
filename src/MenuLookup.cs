using System;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// The optional sign only needs the first visible word. Materialize strings
// for a single draw interval on request. Never replace an existing child menu.
internal sealed class MenuLookup
{
    private readonly MenuCapture capture=new(),probe=new();
    internal ToolbarLookup Toolbar {get;}=new();
    private readonly ModEntry mod;
    private readonly IMonitor log;
    private readonly ModOptions options;
    private readonly Voice voice;
    private IClickableMenu? target;
    private bool available,requested,fromPad,probing;
    private Area sign;

    internal MenuLookup(ModEntry mod,IModHelper helper,IMonitor log,ModOptions options,Voice voice,string id)
    {
        this.mod=mod;this.log=log;this.options=options;this.voice=voice;
        helper.Events.GameLoop.GameLaunched+=(_,_)=>{
            try{MenuCapture.Install(id,message=>log.Log(message,LogLevel.Warn));available=true;}
            catch(Exception ex){log.Log("Menu lookup unavailable. Dialogue and board lookup still work. "+ex,LogLevel.Warn);}
        };
        helper.Events.Display.RenderingActiveMenu+=(_,e)=>Begin(e.SpriteBatch);
        helper.Events.Display.RenderedActiveMenu+=(_,e)=>End(e.SpriteBatch);
        helper.Events.Display.RenderingHud+=(_,e)=>{
            if(available&&mod.CanReadToolbar)Toolbar.Begin(e.SpriteBatch,mod.ChineseLookup);
        };
        helper.Events.Display.Rendered+=(_,_)=>{
            Toolbar.FinishFrame();
            if(requested||probing)Cancel();
        };
    }
    internal void Cancel()
    {
        Toolbar.Clear();capture.Clear();probe.Clear();requested=probing=false;target=null;sign=default;
    }
    // The vanilla carpenter can open paint, then appearance, on top of
    // the same parent. Never traverse or replace an unknown child.
    internal static IClickableMenu? Focus(IClickableMenu? root)
    {
        if(root is CarpenterMenu&&root.GetChildMenu() is BuildingPaintMenu paint)root=paint;
        if(root is CarpenterMenu or BuildingPaintMenu&&root.GetChildMenu() is BuildingSkinMenu skin)return skin;
        return root;
    }
    private static IClickableMenu? Current=>Focus(Game1.activeClickableMenu);
    internal static ReadingMenu? Active=>Current is { } menu?menu as ReadingMenu??menu.GetChildMenu() as ReadingMenu:null;
    internal void ShowSign(SpriteBatch batch)
    {
        target=Current;
        sign=mod.DrawHint(batch);
    }
    // World toolbar tips have their own narrow trigger and never use the generic menu probe.
    internal static bool Supports(IClickableMenu? menu,bool duringEvent=false,bool englishOnly=false)
    {
        if(menu is null or RecordMenu or ReadingMenu or DialogueBox{transitioning:true}||menu.GetChildMenu()!=null)return false;
        // Native word positioning uses English font metrics. On a Chinese UI
        // only a positive English probe can open the standard child reader.
        if(menu is DialogueBox box){
            if(box.questionFinishPauseTimer>0)return false;
            if(englishOnly||box.isQuestion)return true;
            return !duringEvent&&!ModEntry.PlainDialogue(box,box);
        }
        if(duringEvent&&menu is not (ShopMenu or ItemGrabMenu or StorageContainer or ItemListMenu or TutorialMenu))return false;
        return englishOnly||menu is not Billboard board||!Board.Daily(board)||Game1.questOfTheDay==null;
    }
    private bool Allowed(IClickableMenu? menu)=>available&&Supports(menu,Game1.eventUp,mod.ChineseLookup)&&Context.IsWorldReady&&
        !Game1.game1.takingMapScreenshot&&StudyControls.AcceptsInput(menu)&&Game1.uiViewport.Width>=310&&Game1.uiViewport.Height>=200;
    internal bool Clicked(SButton button)
    {
        if(button!=SButton.MouseLeft||sign.W==0||target==null||target!=Current)return false;
        var mouse=Game1.getMousePosition(true);
        return sign.Hit(mouse.X,mouse.Y);
    }
    internal bool TryOpen(SButton button)
    {
        var menu=Current;
        if(menu==null)return false;
        if(!Clicked(button)&&!StudyControls.Opens(button,options,mod.Controls,menu))return false;
        if(options.LookupHint&&(target!=menu||sign.W==0))return false;
        if(mod.ChineseLookup&&(target!=menu||!probe.HasText))return false;
        if(!Allowed(menu))return false;
        target=menu;fromPad=StudyControls.Pad(button);requested=true;
        return true;
    }
    private void Begin(SpriteBatch batch)
    {
        var menu=Current;
        sign=default;
        if(requested){
            if(menu==target)capture.Begin(batch,Game1.uiViewport.Width,Game1.uiViewport.Height,target,mod.ChineseLookup);
            return;
        }
        if(!mod.CanProbe(batch)||!Allowed(menu)){target=null;return;}
        target=menu;probing=true;
        probe.Probe(batch,Game1.uiViewport.Width,Game1.uiViewport.Height,menu,mod.ChineseLookup);
    }
    private void End(SpriteBatch batch)
    {
        if(probing){
            probe.End();probing=false;
            if(probe.HasText&&target==Current&&mod.CanHint(batch))
                ShowSign(batch);
            return;
        }
        if(!requested)return;
        capture.End();
        try{
            if(target==null||Context.IsSplitScreen||Current!=target||!Allowed(target))return;
            if(capture.Lines.Count==0){
                Game1.showGlobalMessage("DewWords: point to visible English text and try again.");
                return;
            }
            var reader=mod.CreateReader(capture,fromPad);
            target.SetChildMenu(reader);
        }
        catch(Exception ex){log.Log("Could not open menu lookup: "+ex.Message,LogLevel.Warn);}
        finally{Cancel();}
    }
    internal void Input(ReadingMenu reader,SButton button,IInputHelper input)
    {
        var action=StudyControls.Resolve(button,options,input,mod.Controls);
        if(action==StudyAction.None)return;
        ModEntry.SuppressMenuButton(input,button);
        try{
            if(StudyControls.Mouse(button)){
                var mouse=Game1.getMousePosition(true);
                reader.Pointer(button,action,mouse.X,mouse.Y);
            }else reader.Command(action,StudyControls.Pad(button));
        }
        catch(Exception ex){
            voice.Stop();
            log.Log("Could not process menu lookup: "+ex.Message,LogLevel.Warn);
            if(Active==reader)reader.exitThisMenu(false);
        }
    }
}
