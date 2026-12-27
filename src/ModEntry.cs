using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.BellsAndWhistles;

namespace DewWords;

internal sealed class EnglishMetrics : IMetrics
{
    private readonly float zoom;
    internal EnglishMetrics(float zoom)=>this.zoom=zoom;
    public int Height=>(int)(18*zoom);
    public bool Wrap(string s,int index,int x,int width)=>SpriteText.positionOfNextSpace(s,index,x,0)>=width;
    public float Step(string s,int index)
    {
        int next=index+1;
        int dx=SpriteText.getWidthOffsetForChar(s[index]);
        if(next<s.Length)dx+=SpriteText.getWidthOffsetForChar(s[next]);
        return zoom*(8+dx);
    }
}

public sealed class ModEntry: Mod,IHudBlit
{
    private PlayerSettings settings=null!;
    private UpdateNotices updates=null!;
    private ModOptions config=null!;
    private Lexicon? lex;
    private Voice voice=null!;
    private MenuLookup menus=null!;
    private Artwork? art;
    private Texture2D? sheet;
    private SpriteBatch batch=null!;
    internal StudyBindings Controls {get;private set;}=StudyBindings.Default;
    private string key="",padKey="",label="",exitLabel="",padLabel="",keyHint="",padHint="";
    private readonly Selection selection=new();
    private bool controller;
    private StudyBar? bar;
    private readonly MenuTranslation translation=new();
    private readonly Pickups pickups=new();
    private Gramophone gramophone=null!;
    private Favorites? favorites;
    // Load only on an input edge, never from CreateReader (called while rendering).
    internal Favorites? Favorites=>gramophone?.Today==null||Context.IsSplitScreen?null:
        favorites??=new Favorites(Helper.Data,Game1.uniqueIDForThisGame,Game1.player.UniqueMultiplayerID,
            message=>Monitor.Log(message,LogLevel.Warn));
    private TranslationPanel? caption;
    private FavoriteButton? wordStar;
    private int starIndex;
    private Board? board;
    private float opacity=1;
    private bool pickupFault;
    float IHudBlit.Opacity {set=>opacity=value;}
    private bool panelForPad;
    private bool enabled=true, preview,broken;
    private Page? page;
    private Sample? demo;
    private DialogueBox? owner;
    private int active=-1, mx=int.MinValue,my,seen,sw,sh,dialogueTop;
    private string? token;
    private Geometry geometry;
    private Artwork.Layout panel;
    private readonly record struct Geometry(int X,int Y,int W,int H,int Q,int Mode,float Zoom,int Row,int Stack,
        bool Portrait,string? ResourceKey,string? Line);
    public override void Entry(IModHelper helper)
    {
        settings=new PlayerSettings(helper.Data,helper.DirectoryPath,message=>Monitor.Log(message,LogLevel.Warn));
        updates=new UpdateNotices(message=>Monitor.LogOnce(message,LogLevel.Trace));
        config=settings.Load();
        gramophone=new Gramophone(helper,Monitor,ModManifest.UniqueID);
        voice=new Voice();
        voice.Configure(config);
        if(config.VoiceEnabled)_=new SpeechMixer(voice,helper.Events.GameLoop,Monitor);
        menus=new MenuLookup(this,helper,Monitor,config,voice,ModManifest.UniqueID);
        SetControls(config.Bindings);
        if(config.PendingBindingHint&&config.GramophoneEnabled&&config.LookupHint)
            helper.Events.GameLoop.SaveLoaded+=StartWelcome;
        helper.Events.Input.ButtonPressed+=Pressed;
        helper.Events.Display.RenderedActiveMenu+=Paint;
        helper.Events.Display.RenderedHud+=PaintHud;
        helper.Events.Content.AssetsInvalidated+=(_,_)=>{pickups.ClearLabels();translation.Clear();caption=null;};
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>{
            SetControls(StudyControls.ForMenu(config,Game1.activeClickableMenu));
            Prepare(false);StartTranslations();
        };
        helper.Events.GameLoop.DayStarted+=(_,_)=>{
            if(enabled&&config.GramophoneEnabled)gramophone.StartDay();
        };
        helper.Events.Player.Warped+=(_,e)=>{
            if(!e.IsLocalPlayer)return;
            menus.Toolbar.Clear();
            voice.Stop();
            if(enabled&&config.GramophoneEnabled&&e.NewLocation is FarmHouse&&gramophone.Today!=null)
                gramophone.CheckHome();
        };
        helper.Events.Display.MenuChanged+=(_,e)=>{
            menus.Cancel();preview=false;Clear();
            SetControls(StudyControls.ForMenu(config,e.NewMenu));
            if(English&&e.NewMenu is DialogueBox or Billboard)Prepare(true);
            else if(art==null&&Context.IsWorldReady&&ProbeMenus)Prepare(false);
        };
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{menus.Cancel();preview=false;Clear();ReleaseSheet();translation.Mods.Clear();favorites=null;};
        Monitor.Log($"DewWords {ModManifest.Version} | {keyHint}/{padHint} lookup, {config.PreviewKey} preview, {config.ToggleKey} on/off, controller {config.ControllerEnabled}",LogLevel.Info);
    }

    private void StartWelcome(object? sender,SaveLoadedEventArgs args)
    {
        if(!English||Context.IsSplitScreen)return;
        Helper.Events.GameLoop.SaveLoaded-=StartWelcome;
        var hint=new BindingHint(config.Bindings,config.ControllerEnabled);
        bool drawn=false;
        void Draw(object? _,RenderedHudEventArgs e)
        {
            if(!config.PendingBindingHint||!CanHint(e.SpriteBatch)||!Context.IsPlayerFree||
                !Game1.game1.IsActive||Game1.game1.takingMapScreenshot)return;
            drawn=hint.Draw(art!,Canvas(e.SpriteBatch),Game1.uiViewport.Width,Game1.uiViewport.Height);
        }
        void Stop(object? _,ReturnedToTitleEventArgs? e)
        {
            Helper.Events.Display.RenderedHud-=Draw;
            Helper.Events.GameLoop.OneSecondUpdateTicked-=Tick;
            Helper.Events.GameLoop.ReturnedToTitle-=Stop;
            if(config.PendingBindingHint)Helper.Events.GameLoop.SaveLoaded+=StartWelcome;
        }
        void Tick(object? _,OneSecondUpdateTickedEventArgs e)
        {
            if(!config.PendingBindingHint){Stop(null,null);return;}
            if(!drawn)return;
            drawn=false;
            if(!hint.Tick())return;
            config.PendingBindingHint=false;
            Stop(null,null);
            settings.Save(config);
        }
        Helper.Events.Display.RenderedHud+=Draw;
        Helper.Events.GameLoop.OneSecondUpdateTicked+=Tick;
        Helper.Events.GameLoop.ReturnedToTitle+=Stop;
    }
    private void SetControls(StudyBindings keys)
    {
        if(ReferenceEquals(Controls,keys)&&label.Length!=0)return;
        Controls=keys;
        string Button(bool pad,StudyAction action)=>StudyControls.Label(keys,pad,action);
        key=config.VoiceEnabled?Button(false,StudyAction.Word):"";
        padKey=config.VoiceEnabled?Button(true,StudyAction.Word):"";
        keyHint=Button(false,StudyAction.Toggle);
        padHint=Button(true,StudyAction.Toggle);
        label=keyHint+" 查词  "+config.PreviewKey+" 关闭";
        exitLabel=keyHint+" 退出查词  "+config.PreviewKey+" 关闭";
        padLabel=padHint+" 退出查词    "+config.PreviewKey+" 关闭";
        bar=null;
    }

    internal bool SaveSettings(SettingsView draft)
    {
        var next=config with {};
        draft.ApplyTo(next);
        if(!settings.Save(next))return false;
        bool enablePickups=next.PickupNames&&!config.PickupNames;
        // Open menus share the original options instance. Commit only after a successful save.
        draft.ApplyTo(config);
        SetControls(config.Bindings);
        voice.Configure(config);
        if(enablePickups){pickupFault=false;Prepare(false);}
        return true;
    }
    internal ReadingMenu CreateReader(MenuCapture capture,bool fromPad,ToolbarPreview? toolbar=null)
    {
        var today=Today;
        Clear();
        return new ReadingMenu(this,art!,lex!,voice,config with{Bindings=Controls},translation,today,capture,fromPad,favorites,toolbar);
    }
    private void Clear()
    {
        gramophone?.Today?.NewPage();
        if(page!=null)voice.Stop();
        selection.Set(-1);panelForPad=controller=false;
        owner=null;token=null;page=null;demo=null;board=null;caption=null;wordStar=null;bar=null;active=-1;mx=int.MinValue;
    }
    private void ReleaseSheet()
    {
        sheet?.Dispose();sheet=null;art=null;lex=null;
        translation.Font=null;
        translation.Clear();pickups.Clear();
    }
    private void StartTranslations()
    {
        if(!enabled||broken||Context.IsSplitScreen||!Context.IsWorldReady||!config.ReadModTranslations||!(English||ChineseLookup))return;
        try{translation.Mods.Start(Helper,ModManifest.UniqueID);}
        catch(Exception ex){Monitor.Log("Local mod translations unavailable. "+ex.Message,LogLevel.Warn);}
    }
    // Resource I/O belongs to menu/activation events, never to either draw callback.
    private void Prepare(bool dictionary,bool record=false)
    {
        if(!enabled||broken||Context.IsSplitScreen)return;
        bool hud=config.PickupNames&&Context.IsWorldReady&&English&&!pickupFault;
        if(!dictionary&&!hud&&!record&&!(Context.IsWorldReady&&ProbeMenus))return;
        try{
            var device=Game1.graphics.GraphicsDevice;
            if(sheet==null||sheet.IsDisposed||sheet.GraphicsDevice!=device){
                ReleaseSheet();
                art=new Artwork(Path.Combine(Helper.DirectoryPath,"assets","type.bin"),out var pixels);
                translation.Font=art;
                sheet=new Texture2D(device,Artwork.Width,art.Height,false,SurfaceFormat.Color);
                sheet.SetData(pixels);
            }
            if(dictionary)lex??=new Lexicon(Path.Combine(Helper.DirectoryPath,"assets","lex.bin"),
                message=>Monitor.Log(message,LogLevel.Warn),Helper.ModRegistry.IsLoaded);
        }catch(Exception ex){
            broken=true;
            Clear();ReleaseSheet();
            Monitor.Log("Could not prepare DewWords resources. "+ex,LogLevel.Error);
            return;
        }
        if(hud){
            try{pickups.Prepare(translation);}
            catch(Exception ex){
                pickupFault=true;
                Monitor.Log("Pickup names unavailable: "+ex.Message,LogLevel.Warn);
            }
        }
    }
    private bool Ready(SpriteBatch target)=>sheet!=null&&!sheet.IsDisposed&&sheet.GraphicsDevice==target.GraphicsDevice;
    private bool ProbeMenus=>English&&config.LookupHint||ChineseLookup;
    internal bool CanProbe(SpriteBatch target)=>enabled&&!broken&&ProbeMenus&&!Context.IsSplitScreen&&Ready(target);
    internal bool CanHint(SpriteBatch target)=>config.LookupHint&&CanProbe(target);
    internal bool CanReadToolbar=>enabled&&!broken&&Game1.activeClickableMenu==null&&Context.IsWorldReady&&(English||ChineseLookup);
    private string HintKey=>config.ControllerEnabled&&Game1.options.gamepadControls?padHint:keyHint;
    internal Area DrawHint(SpriteBatch target)=>art!.Hint(Canvas(target),Game1.uiViewport.Width,Game1.uiViewport.Height,HintKey);
    // Native pickup messages also render under menus, e.g. after opening a geode.
    private void PaintHud(object? sender,RenderedHudEventArgs e)
    {
        if(menus.Toolbar.Pending)
            menus.Toolbar.End(CanHint(e.SpriteBatch)?art:null,Canvas(e.SpriteBatch),HintKey);
        if(!config.PickupNames||!enabled||broken||pickupFault||!Context.IsWorldReady||Context.IsSplitScreen||
            !English||Game1.game1.takingMapScreenshot)return;
        try{
            if(!Ready(e.SpriteBatch)||!pickups.HasLabels())return;
            batch=e.SpriteBatch;
            pickups.Draw(this,art!,Game1.uiViewport.Width,Game1.uiViewport.Height);
        }catch(Exception ex){
            pickupFault=true;
            Monitor.Log("Pickup labels disabled: "+ex.Message,LogLevel.Warn);
        }finally{opacity=1;}
    }
    private static bool English=>LocalizedContentManager.CurrentLanguageCode==LocalizedContentManager.LanguageCode.en;
    internal bool ChineseLookup=>config.EnglishInChinese&&LocalizedContentManager.CurrentLanguageCode==LocalizedContentManager.LanguageCode.zh;
    internal IBlit Canvas(SpriteBatch target){batch=target;return this;}
    private void HandleRecord(ButtonPressedEventArgs e)
    {
        if(gramophone.Today==null)return;
        bool padAction=e.Button==SButton.ControllerA;
        if(padAction ? !config.ControllerEnabled : !Bound(e.Button,Game1.options.actionButton))return;
        if(!Context.IsPlayerFree||Context.IsSplitScreen||Game1.eventUp||
           Game1.player.UsingTool||Game1.player.isEating)return;
        // A gamepad can leave the cursor over an unrelated object. Only consider the facing tile.
        var tile=padAction?Utility.getTranslatedVector2(Game1.player.Tile,Game1.player.FacingDirection,1):
            e.Button==SButton.MouseRight?e.Cursor.Tile:e.Cursor.GrabTile;
        if(!Gramophone.TargetsGramophone(Game1.currentLocation,tile,Game1.player.TilePoint)||
           Game1.uiViewport.Width<310||Game1.uiViewport.Height<200)return;
        Prepare(false,true);
        if(art==null)return;
        var album=new RecordMenu(this,art,gramophone.Yesterday,config.VoiceEnabled?voice:null,config,padAction,GetUpdate(art));
        Helper.Input.Suppress(e.Button);
        Game1.activeClickableMenu=album;
    }
    internal UpdateView? GetUpdate(Artwork art)
    {
        if(!config.UpdateHint)return null;
        var notice=updates.Check(Helper.ModRegistry.Get(ModManifest.UniqueID),ModManifest.Version,Helper.Data);
        return notice==null?null:new UpdateView(art,notice,updates.Open);
    }
    private static bool Bound(SButton button,InputButton[] bindings)
    {
        foreach(var binding in bindings)
            if(binding.ToSButton()==button)return true;
        return false;
    }
    // Game1 maps vertical stick tilt to a separate scroll before the reader is drawn.
    // A stick click may tilt it without crossing SMAPI's digital direction threshold.
    internal static void SuppressMenuButton(IInputHelper input,SButton button)
    {
        input.Suppress(button);
        if(button!=SButton.RightStick)return;
        input.Suppress(SButton.RightThumbstickUp);
        input.Suppress(SButton.RightThumbstickDown);
    }
    internal bool CommandHeld=>OperatingSystem.IsMacOS()&&StudyControls.CommandHeld(Helper?.Input);
    private void Pressed(object? sender,ButtonPressedEventArgs e)
    {
        var input=Helper.Input;
        if(broken||Context.IsSplitScreen||!StudyControls.AcceptsInput(Game1.activeClickableMenu)||input.IsSuppressed(e.Button))return;
        // Leave system shortcuts such as Cmd+Q alone, including while rebinding.
        if(CommandHeld&&!StudyControls.Pad(e.Button))return;
        if(Game1.activeClickableMenu is RecordMenu album){
            if(album.GetChildMenu()!=null||album.PassThrough(e.Button,input))return;
            if(album.Capturing||RecordMenu.LocalKey(e.Button)||album.FavoriteKey(e.Button)||e.Button==config.ReadKey&&e.Button.TryGetKeyboard(out _)
                ||config.ControllerEnabled&&RecordMenu.Handles(e.Button)){
                Helper.Input.Suppress(e.Button);
                album.Command(e.Button,input);
                return;
            }
            // Clicks need the cursor position provided by the game.
            if(e.Button!=config.ToggleKey||e.Button is SButton.MouseLeft or SButton.MouseRight)return;
        }
        if(e.Button==config.ToggleKey){
            Helper.Input.Suppress(e.Button);
            enabled=!enabled;preview=false;Clear();
            if(!enabled){
                gramophone.CancelDelivery();
                voice.Stop();
                menus.Cancel();
                MenuLookup.Active?.exitThisMenu(false);
                if(Game1.activeClickableMenu is RecordMenu menu)menu.exitThisMenu();
                ReleaseSheet();
                translation.Mods.Clear();
            }else{
                if(config.GramophoneEnabled&&Context.IsWorldReady)gramophone.StartDay();
                Prepare(Game1.activeClickableMenu is DialogueBox or Billboard);
                StartTranslations();
            }
            string msg=enabled?"DewWords ON":"DewWords OFF";
            if(Context.IsWorldReady) Game1.showGlobalMessage(msg);
            Monitor.Log(msg,LogLevel.Info);
            return;
        }
        if(!enabled)return;
        if(Game1.activeClickableMenu==null&&e.Button!=config.PreviewKey){
            if(menus.Toolbar.Request(e.Button,config,Controls,input) is { } tip){
                try{
                    Prepare(true);
                    if(broken||lex==null)return;
                    _=Favorites;
                    var menu=CreateReader(tip,StudyControls.Pad(e.Button),menus.Toolbar.Preview());
                    SuppressMenuButton(input,e.Button);
                    Game1.activeClickableMenu=menu;
                }
                catch(Exception ex){Monitor.Log("Could not open toolbar lookup: "+ex.Message,LogLevel.Warn);}
                finally{menus.Toolbar.Clear();}
                return;
            }
            if(config.GramophoneEnabled)HandleRecord(e);
            return;
        }
        if(MenuLookup.Active is { } reader){
            menus.Input(reader,e.Button,Helper.Input);
            return;
        }
        if(Game1.activeClickableMenu!=null&&page!=null&&NativeInput(e.Button,page,input))return;
        if(Game1.activeClickableMenu!=null&&(English||ChineseLookup)&&!preview&&menus.TryOpen(e.Button)){
            Prepare(true);
            if(!broken&&lex!=null){
                _=Favorites;
                SuppressMenuButton(input,e.Button);
            }
            else menus.Cancel();
            return;
        }
        if(e.Button==config.PreviewKey || (preview&&e.Button==SButton.Escape)){
            if(Game1.activeClickableMenu is TitleMenu){
                Helper.Input.Suppress(e.Button);Clear();
                if(!preview){Prepare(true);SetControls(StudyControls.ForMenu(config,Game1.activeClickableMenu,true));}
                preview=!preview&&!broken;
            }
            else if(Context.IsPlayerFree&&Game1.activeClickableMenu==null){
                Helper.Input.Suppress(e.Button);
                if(English)Game1.drawObjectDialogue(Sample.Practice);
                else Game1.showGlobalMessage("DewWords: switch to English or use F6 at the title screen.");
            }
            return;
        }
        if(preview&&(e.Button==SButton.MouseLeft||e.Button==SButton.MouseRight)){
            Helper.Input.Suppress(e.Button);return;
        }
    }
    private bool Male=>UseMaleVoice(owner?.characterDialogue?.speaker?.Gender);
    private ListeningDay? Today=>preview||Practice?null:gramophone.Today;
    private void Speak(Page current,StudyAction action)
    {
        if(!config.VoiceEnabled)return;
        int index=selection.SpeechIndex(action,active);
        bool male=Male;
        var word=index<0?default:current.Lookup(index);
        string text=index<0?current.VoiceText:word.Head;
        try{voice.Say(text,action==StudyAction.Slow,male);}
        catch(Exception ex){Monitor.Log("Speech unavailable: "+ex.Message,LogLevel.Warn);}
        if(Today is not ListeningDay day)return;
        if(index>=0)day.Word(word,male);
        else{
            string? line=Translation.CurrentLine(owner?.characterDialogue);
            day.Line(text,line!=null&&line.Trim()==text.Trim()?translation.Resolve(line,owner):null,male);
        }
    }
    internal static bool UseMaleVoice(Gender? gender)=>gender==Gender.Male;
    private bool Practice=>demo!=null||owner?.characterDialogue==null&&token==Sample.Practice;
    private string? Speaker=>owner?.characterDialogue?.speaker?.Name;
    private string FavoriteKey(bool pad)=>StudyControls.Label(Controls,pad,StudyAction.Favorite);
    private FavoriteButton? WordStar(int index,Entry entry)
    {
        if(wordStar!=null&&starIndex==index)return wordStar;
        starIndex=index;
        return wordStar=Today is { } day?FavoriteButton.Word(favorites,day.Day,entry,Male,Speaker):null;
    }
    private (string English,string? Chinese) SelectedSentence(string? chinese)
    {
        string visible=page!.Text;
        int position=page.Marks[selection.Index].Start;
        string? line=Translation.CurrentLine(owner?.characterDialogue);
        if(line==null||visible==line)return FavoriteSentence.Select(visible,position,chinese);
        // A long speech can span several boxes. Only pair the full translation if
        // the visible fragment has an unambiguous position in the original line.
        int start=line.IndexOf(visible,StringComparison.Ordinal);
        return start>=0&&start==line.LastIndexOf(visible,StringComparison.Ordinal)
            ?FavoriteSentence.Select(line,start+position,chinese)
            :FavoriteSentence.Select(visible,position,null);
    }
    private StudyBar? Dock(bool pad)
    {
        if(pad||!selection.Active)return null;
        return bar??=new StudyBar(art!,Controls,config.VoiceEnabled,sw,sw>=640&&sh>=480?2:1);
    }
    private void ShowTranslation(bool fromPad)
    {
        if(caption!=null){
            if(!caption.Next())caption=null;
            return;
        }
        string line=Translation.CurrentLine(owner?.characterDialogue)??page!.Text;
        bool fromMod=false;
        string? text=Practice?TranslationPanel.Example:board?.Translate()??translation.Resolve(line,owner,out fromMod);
        Today?.Line(line,text,Male);
        FavoriteButton? star=null;
        if(selection.Active&&favorites!=null&&Today is { } day)
            star=FavoriteButton.Sentence(favorites,day.Day,SelectedSentence(text),Male,Speaker);
        if(text!=null)text=MenuTranslation.MatchLayout(line,text);
        else text=MenuTranslation.Gloss(page!);
        caption=new TranslationPanel(art!,text,sw,sh,dialogueTop,fromPad,StudyControls.Label(Controls,fromPad,StudyAction.Translate),
            selection.Active,star,FavoriteKey(fromPad),fromMod,Dock(fromPad),selection.Active?page!.Anchor(selection.Focus):default);
    }
    internal static bool PlainDialogue(IClickableMenu? m,DialogueBox? box)=>
        box!=null&&m==box&&box.GetType()==typeof(DialogueBox)&&!box.isQuestion&&
        !box.transitioning&&box.questionFinishPauseTimer<=0&&box.GetChildMenu()==null;
    private bool Eligible()
    {
        var m=Game1.activeClickableMenu;
        if(preview)return m is TitleMenu&&TitleMenu.subMenu==null&&m.GetChildMenu()==null&&demo!=null;
        if(board!=null)return English&&board.Current(m)&&Game1.uiViewport.Width==sw&&Game1.uiViewport.Height==sh;
        if(owner==null||!PlainDialogue(m,owner)||!English)return false;
        return Game1.uiViewport.Width==sw&&Game1.uiViewport.Height==sh&&
            SamePage(owner,Source(owner),Measure(owner));
    }
    // Keep the original dialogue/quest, including its official translation and speaker.
    private bool NativeInput(SButton button,Page current,IInputHelper input)
    {
        bool locked=selection.Active;
        bool sign=!locked&&menus.Clicked(button);
        var action=sign?StudyAction.Toggle:StudyControls.Resolve(button,config,input,Controls,passive:!locked);
        if(!locked){
            // Passive hover never takes over the game's clicks, tool buttons or movement.
            if(action==StudyAction.Toggle){
                if(!sign&&!StudyControls.Opens(button,config,Controls,Game1.activeClickableMenu))return false;
            }else if(!(caption!=null&&action==StudyAction.Back)){
                if(button!=config.ReadKey&&button!=config.TranslationKey||!button.TryGetKeyboard(out _)||
                    !StudyControls.SafeShortcut(button)||StudyControls.GameUses(button))return false;
            }
        }
        if(!Eligible())return false;
        if(locked&&StudyControls.Mouse(button)){
            var mouse=Game1.getMousePosition(true);
            var clicked=StudyBar.Click(button,action,mouse.X,mouse.Y,controller?null:bar,panel,wordStar,caption);
            if(clicked!=StudyAction.None)action=clicked;
            else if(action==StudyAction.Word||action==StudyAction.Favorite&&caption==null){
                int hit=current.Hit(mouse.X,mouse.Y,seen);
                if(hit<0)action=StudyAction.Block;
                else{selection.Set(hit);caption=null;}
            }
        }
        if(locked&&action==StudyAction.None&&(Bound(button,Game1.options.actionButton)||
            Bound(button,Game1.options.menuButton)||Bound(button,Game1.options.useToolButton)))action=StudyAction.Block;
        if(action==StudyAction.None)return false;
        if(action==StudyAction.Toggle&&!locked&&!current.Visible(0,seen))return false;
        input.Suppress(button);
        bool pad=StudyControls.Pad(button);
        if(action is StudyAction.Back or StudyAction.Toggle){
            if(action==StudyAction.Back&&caption!=null){caption=null;controller=pad;return true;}
            selection.Set(locked?-1:current.Visible(active,seen)?active:0);
            if(!locked&&Today!=null)_=Favorites;
            wordStar=null;
            panel=default;
            controller=pad;
            active=-1;
            var cursor=Game1.getMousePosition(true);
            mx=locked?int.MinValue:cursor.X;my=cursor.Y;
            caption=null;
            if(locked)voice.Stop();
            return true;
        }
        if(action==StudyAction.Block)return true;
        selection.CancelHover();
        // Advance by the number of lines the player actually saw before resizing the panel.
        bool changeDevice=controller!=pad&&caption!=null;
        controller=pad;
        if(action==StudyAction.Favorite&&locked){
            if(caption!=null)caption.Favorite?.Toggle();
            else if(favorites!=null)
                WordStar(selection.Index,current.Lookup(selection.Index))?.Toggle(SelectedSentence(null).English);
        }else if(action==StudyAction.Translate)ShowTranslation(pad);
        else if(action is StudyAction.Word or StudyAction.Page or StudyAction.Slow)Speak(current,action);
        else if(selection.Move(action,current,seen)){
            caption=null;
            Today?.Focus(selection.Index,Environment.TickCount64);
        }
        if(changeDevice)caption?.SetInput(art!,pad,StudyControls.Label(Controls,pad,StudyAction.Translate),locked,FavoriteKey(pad),Dock(pad));
        return true;
    }
    private static string? Source(DialogueBox box)=>box.characterDialogue==null
        ?(box.dialogues.Count>0?box.dialogues[0]:null)
        :(box.characterDialoguesBrokenUp is {Count:>0}?box.characterDialoguesBrokenUp.Peek():null);
    private static Geometry Measure(DialogueBox box)=>new(box.x,box.y,box.width,box.height,
        box.heightForQuestions,box.isQuestion?1:0,SpriteText.FontPixelZoom,
        box.characterDialogue?.currentDialogueIndex??-1,box.characterDialoguesBrokenUp?.Count??0,Game1.options.showPortraits,
        box.characterDialogue?.TranslationKey,Translation.CurrentLine(box.characterDialogue));
    private bool SamePage(DialogueBox box,string? source,Geometry g)=>
        owner==box&&ReferenceEquals(token,source)&&geometry==g&&box.characterIndexInDialogue>=seen;
    private void MapPage(DialogueBox box)
    {
        // Catch page changes even when a single menu stays open. Poll only raw string references
        // and layout values. Avoid allocations from getCurrentString() in the steady state.
        string? source=Source(box);
        var g=Measure(box);
        if(SamePage(box,source,g))return;
        float scale=g.Zoom;
        Clear();
        token=source;geometry=g;owner=box;
        string text=box.getCurrentString();
        if(string.IsNullOrWhiteSpace(text)){page=null;owner=null;return;}
        int top=box.y+8, width=box.width;
        if(box.isQuestion){top+=4+box.height-box.heightForQuestions;width-=16;}
        else if(box.isPortraitBox())width-=484;
        if(scale<4)top+=2*(int)((4-scale)*4);
        dialogueTop=top;
        var notes=lex!.Context?.ForLine(g.ResourceKey,g.Line,text,g.ResourceKey==null?null:Game1.player?.Name);
        page=new Page(text,box.x+8,top,Math.Max(32,width),new EnglishMetrics(scale),lex,notes);
    }
    private void Paint(object? sender,RenderedActiveMenuEventArgs e)
    {
        if(!enabled||broken||MenuLookup.Active!=null)return;
        if(Context.IsSplitScreen){if(page!=null)Clear();return;}
        var menu=Game1.activeClickableMenu;
        bool test=preview&&menu is TitleMenu&&TitleMenu.subMenu==null&&menu.GetChildMenu()==null;
        if(preview&&!test){preview=false;Clear();}
        var box=menu as DialogueBox;
        var posting=menu as Billboard;
        bool daily=posting!=null&&Board.Daily(posting)&&Game1.questOfTheDay!=null;
        if(!test&&(!English||!daily&&(box==null||box.transitioning||box.GetChildMenu()!=null))){
            if(page!=null||board!=null)Clear();
            return;
        }
        try{
            if(lex==null||!Ready(e.SpriteBatch))return;
            batch=e.SpriteBatch;
            int w=Game1.uiViewport.Width,h=Game1.uiViewport.Height;
            if(w!=sw||h!=sh){Clear();sw=w;sh=h;}
            if(w<310||h<200)return;
            int visible;
            if(test){
                if(demo==null){demo=new Sample(art!,lex!,w,h);page=demo.Sheet;dialogueTop=demo.Y;}
                visible=int.MaxValue;
            }else if(daily){
                if(board==null||!board.Current(posting)){
                    Clear();
                    board=new Board(posting!,Game1.questOfTheDay!,Game1.dialogueFont,lex!);
                    page=board.Sheet;dialogueTop=board.Top;
                }
                visible=int.MaxValue;
            }else{
                MapPage(box!);
                visible=box!.characterIndexInDialogue;
            }
            if(page==null)return;
            if(selection.Active&&!Game1.game1.IsActiveNoOverlay){
                selection.Set(-1);caption=null;active=-1;mx=int.MinValue;
            }
            bool locked=selection.Active,usingPad=locked&&controller;
            var dock=Dock(usingPad);
            if(test)demo!.Show(this,usingPad?padLabel:locked?exitLabel:label);
            int selected=active;
            if(locked){
                if(!usingPad){
                    Point mouse=Game1.getMousePosition(true);
                    if(mx!=mouse.X||my!=mouse.Y){
                        mx=mouse.X;my=mouse.Y;
                        if(caption==null)
                            selection.Point(panel.Contains(mx,my)?-1:page.Hit(mx,my,visible),Environment.TickCount64);
                    }
                    int hit=selection.Hovered;
                    if(hit>=0){
                        selection.Set(hit);
                        Today?.Focus(hit,Environment.TickCount64);
                    }
                }
                selected=selection.Index;
            }
            else{
                Point mouse=Game1.getMousePosition(true);
                if(panelForPad||mx!=mouse.X||my!=mouse.Y||seen!=visible){
                    bool moved=!panelForPad&&mx!=int.MinValue&&(mx!=mouse.X||my!=mouse.Y);
                    mx=mouse.X;my=mouse.Y;
                    selected=page.Hit(mx,my,visible);
                    if(test&&selected<0)selected=demo!.DefaultIndex;
                    if(moved&&selected!=active&&caption==null){
                        selection.Set(-1);
                        Today?.Focus(selected,Environment.TickCount64);
                    }
                }
            }
            seen=visible;
            if(gramophone.Today is {Waiting:true} day){
                bool visibleChoice=caption==null&&usingPad==panelForPad&&Game1.game1.IsActiveNoOverlay;
                day.Observe(page,visibleChoice?selected:-1,Environment.TickCount64,Male);
            }
            if(selected!=active||panelForPad!=usingPad){
                active=selected;panelForPad=usingPad;
                if(!locked)wordStar=null;
                if(active>=0){
                    var entry=page.Lookup(active);
                    if(locked)WordStar(active,entry);
                    panel=art!.Place(entry,page.Anchor(locked?selection.Focus:active),w,h,dialogueTop,
                        usingPad?padKey:locked?key:config.VoiceEnabled?config.ReadKey.ToString():"",
                        usingPad,Controls,wordStar,wordStar==null?"":FavoriteKey(usingPad),dock);
                }
            }
            if(config.LookupHint&&caption==null&&!locked&&(active<0||test&&panel.Y>80)&&page.Visible(0,visible)&&
                (test||daily||PlainDialogue(menu,box))&&!Game1.IsChatting&&Game1.game1.IsActiveNoOverlay&&!Game1.game1.takingMapScreenshot)
                menus.ShowSign(batch);
            if(active>=0&&(caption==null||locked)){
                Entry item=page.Lookup(active);
                for(int n=active;n<=item.Last;n++)Artwork.Underline(this,page.Marks[n].Box);
                if(caption==null)art!.Bubble(this,item,panel,wordStar,dock==null?-1:mx,my,passive:!locked);
            }
            caption?.Draw(this,art!,dock!=null,mx,my);
            if(dock!=null){
                dock.Attach(caption?.Bounds??panel.Bounds);
                dock.Draw(this,art!,mx,my);
            }
            string? problem=voice.TakeError();
            if(problem!=null){
                Monitor.Log("Voice: "+problem,LogLevel.Warn);
                until=Environment.TickCount64+4800;
            }
            if(until>Environment.TickCount64)
                art!.Text(this,"DewWords: check English voices and audio output.",12,12,2,0xffffff);
            if(test||dock!=null)menu.drawMouse(batch);
        }
        catch(Exception ex){
            broken=true;Clear();ReleaseSheet();
            Monitor.Log("DewWords overlay disabled for this session. "+ex,LogLevel.Error);
        }
    }
    private long until;
    void IBlit.Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb)
    {
        batch.Draw(sheet!,new Rectangle(x,y,w,h),new Rectangle(sx,sy,sw,sh),
           new Color((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb)*opacity,0f,Vector2.Zero,SpriteEffects.None,0.98f);
    }
}
