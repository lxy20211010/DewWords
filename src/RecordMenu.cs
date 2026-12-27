using System;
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
    internal RecordMenu(ModEntry mod,Artwork art,RecordSide? data,Voice? voice,ModOptions options,bool fromPad,UpdateView? update=null)
    {
        this.mod=mod;this.voice=voice;this.art=art;this.options=options;
        view=new RecordView(art,data,voice!=null,fromPad,mod.Favorites,options,update);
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
            if(!settings.SaveFailed&&settings.Changed(options)){
                bool refresh=options.UpdateHint!=settings.UpdateHint;
                if(!mod.SaveSettings(settings)){settings.SaveFailed=true;return;}
                if(refresh)view.SetUpdate(mod.GetUpdate(art));
            }
            settings=null;SetBounds();return;
        }
        if(manual!=null){manual=null;SetBounds();return;}
        if(view.ActiveUpdate is { } update){update.Back();return;}
        exitThisMenu();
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
    // Check before suppressing input. Alt+Enter and other system shortcuts must not open a browser.
    internal bool PassThrough(SButton button,IInputHelper input)=>button==SButton.Enter&&settings==null&&manual==null&&
        view.ActiveUpdate!=null&&(input.IsDown(SButton.LeftAlt)||input.IsDown(SButton.RightAlt)||
            input.IsDown(SButton.LeftControl)||input.IsDown(SButton.RightControl)||StudyControls.Shift(input)||StudyControls.CommandHeld(input));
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
            case SButton.ControllerA:case SButton.Enter:
                if(view.ActiveUpdate is { } update)update.Confirm();
                else Play(false);
                break;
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
    public override void performHoverAction(int x,int y)=>view.Hover(x,y);
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(mod.CommandHeld)return;
        void ClickBack(){
            if(view.RepeatedBack(x,y))return;
            var panel=view.ActiveUpdate;
            Back();
            panel?.RememberBack(x,y);
        }
        view.Pad=false;
        if(bindings!=null){
            if(bindings.Back.Hit(x,y))ClickBack();
            else bindings.Click(x,y);
            return;
        }
        if(settings!=null){
            if(settings.Back.Hit(x,y))ClickBack();
            else if(settings.EditKeys.Hit(x,y))EditKeys(settings);
            else if(settings.Preview.Hit(x,y))Preview();
            else settings.Click(x,y);
            return;
        }
        if(manual!=null){
            if(manual.Close.Hit(x,y))ClickBack();
            else if(manual.Previous.Hit(x,y))manual.Turn(-1,false);
            else if(manual.Next.Hit(x,y))manual.Turn(1,false);
            return;
        }
        if(view.Settings.Hit(x,y))OpenSettings();
        else if(view.Book.Hit(x,y))OpenBook(false);
        else if(view.Close.Hit(x,y))ClickBack();
        else if(view.Click(x,y))Play(view.SlowButton.Hit(x,y));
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
