using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace DewWords;

internal enum StudyAction { None, Toggle, Back, Previous, Next, Left, Right, Up, Down, Word, Page, Slow, Translate, Favorite, Block }

// Decode only SMAPI button edges. Game menu key callbacks can be synthesized by sticks and triggers.
internal static class StudyControls
{
    internal static readonly StudyAction[] Actions={StudyAction.Toggle,StudyAction.Word,StudyAction.Page,
        StudyAction.Slow,StudyAction.Translate,StudyAction.Previous,StudyAction.Next,StudyAction.Favorite};

    internal static string ActionName(StudyAction action)=>action switch{
        StudyAction.Toggle=>"查词开关",StudyAction.Word=>"朗读单词",StudyAction.Page=>"朗读整页",
        StudyAction.Slow=>"慢读",StudyAction.Translate=>"整段翻译",
        StudyAction.Previous=>"上一页",StudyAction.Next=>"下一页",StudyAction.Favorite=>"收藏词句",_=>""
    };

    internal static string Label(StudyBindings keys,bool pad,StudyAction action)
    {
        var layout=keys.For(pad);
        return action==StudyAction.Slow&&layout.Slow==SButton.None?"Shift+"+Name(layout.Page):Name(layout.Get(action));
    }
    private static string Name(SButton key)=>key switch{
        SButton.LeftStick=>"L3",SButton.RightStick=>"R3",SButton.LeftTrigger=>"LT",SButton.RightTrigger=>"RT",
        SButton.LeftShoulder=>"LB",SButton.RightShoulder=>"RB",SButton.ControllerX=>"X",
        SButton.ControllerY=>"Y",SButton.ControllerA=>"A",SButton.PageUp=>"PgUp",SButton.PageDown=>"PgDn",
        SButton.MouseLeft=>"左键",SButton.MouseRight=>"右键",SButton.MouseMiddle=>"中键",
        SButton.MouseX1=>"侧键1",SButton.MouseX2=>"侧键2",SButton.None=>"点击",
        SButton.OemOpenBrackets=>"[",SButton.OemCloseBrackets=>"]",SButton.OemComma=>",",
        SButton.OemPeriod=>".",SButton.OemMinus=>"-",SButton.OemPlus=>"=",SButton.OemQuestion=>"/",
        SButton.OemSemicolon=>";",SButton.OemPipe or SButton.OemBackslash=>"\\",
        SButton.OemTilde=>"`",SButton.OemQuotes=>"'",_=>key.ToString()
    };

    // SMAPI stores Buttons flags above the keyboard and mouse ranges. TryGetController
    // boxes the enum, even when we only need to distinguish devices.
    internal static bool Pad(SButton button)=>button>=SButton.DPadUp;
    // MonoGame maps the two macOS Command keys to the SDL GUI keys.
    internal static bool CommandHeld(IInputHelper? input)=>
        input!=null&&(input.IsDown(SButton.LeftWindows)||input.IsDown(SButton.RightWindows));
    // Apply the same focus and text-entry guards to button presses and menu hints.
    internal static bool AcceptsInput(IClickableMenu? menu)=>
        Game1.game1.IsActiveNoOverlay&&!Game1.IsChatting&&Game1.textEntry==null&&
        !(menu is GameMenu&&GameMenu.forcePreventClose)&&Game1.keyboardDispatcher?.Subscriber is not TextBox {Selected:true};
    internal static bool Mouse(SButton button)=>button is SButton.MouseLeft or SButton.MouseRight or SButton.MouseMiddle or SButton.MouseX1 or SButton.MouseX2;
    internal static bool SafeShortcut(SButton key)=>Allowed(false,StudyAction.Toggle,key);
    private static bool Allowed(bool pad,StudyAction action,SButton key)
    {
        if(pad)return key switch{
            SButton.LeftStick or SButton.RightStick or SButton.LeftTrigger or SButton.RightTrigger
                or SButton.LeftShoulder or SButton.RightShoulder=>true,
            SButton.ControllerX or SButton.ControllerY or SButton.ControllerA=>action!=StudyAction.Toggle,
            _=>false
        };
        if(key==SButton.None)return action==StudyAction.Slow;
        if(key is SButton.MouseMiddle or SButton.MouseX1 or SButton.MouseX2)return true;
        if(key is SButton.MouseLeft or SButton.MouseRight)return action!=StudyAction.Toggle;
        if(!key.TryGetKeyboard(out _)||key is SButton.Left or SButton.Right or SButton.Up or SButton.Down or
            SButton.Escape or SButton.LeftShift or SButton.RightShift or SButton.LeftControl or SButton.RightControl or
            SButton.LeftAlt or SButton.RightAlt or SButton.LeftWindows or SButton.RightWindows)return false;
        // Enter, Delete, N/Y and Tab also have hard-coded uses outside the controls screen.
        return action!=StudyAction.Toggle||key is not (SButton.Enter or SButton.Space or SButton.Delete or SButton.Back
            or SButton.Tab or SButton.N or SButton.Y or SButton.PageUp or SButton.PageDown);
    }
    internal static bool Valid(StudyBindings? keys)
    {
        if(keys?.Keyboard==null||keys.Gamepad==null)return false;
        foreach(var action in Actions)
            if(!ValidKey(keys.Keyboard,false,action)||!ValidKey(keys.Gamepad,true,action))return false;
        return true;
    }
    // Legacy layouts may already use F or A. Keep all seven existing actions, including
    // the menu toggle fallback. Never swap a player's binding during migration.
    internal static StudyBindings WithFavoriteKey(ModOptions options,bool pad)
    {
        var keys=options.Bindings;
        var layout=keys.For(pad);
        if(layout==null)return keys;
        bool Reserved(SButton key)=>key==options.MenuKey||key==options.ReadKey||key==options.TranslationKey||
            key==options.ToggleKey||key==options.PreviewKey;
        if(layout.Favorite==SButton.F&&pad||layout.Favorite==StudyBindings.Default.For(pad).Favorite&&
            (!ValidKey(layout,pad,StudyAction.Favorite)||Reserved(layout.Favorite))){
            var choices=pad
                ?new[]{SButton.ControllerA,SButton.LeftStick,SButton.ControllerX,SButton.ControllerY,SButton.LeftTrigger,
                    SButton.RightTrigger,SButton.LeftShoulder,SButton.RightShoulder,SButton.RightStick}
                :new[]{SButton.G,SButton.V,SButton.R,SButton.T,SButton.C,SButton.B,SButton.H,SButton.J,
                    SButton.K,SButton.L,SButton.M,SButton.N,SButton.P};
            foreach(var key in choices)
                if(layout.Match(key)==StudyAction.None&&!Reserved(key))
                    return keys.With(pad,layout with{Favorite=key});
        }
        return keys;
    }
    private static bool ValidKey(StudyKeys keys,bool pad,StudyAction action)
    {
        var key=keys.Get(action);
        return Allowed(pad,action,key)&&(key==SButton.None||keys.Match(key)==action);
    }
    internal static string Assign(ModOptions options,StudyBindings current,bool pad,StudyAction action,
        SButton button,out StudyBindings result)
    {
        result=current;
        var layout=current.For(pad);
        if(button==SButton.None||pad!=Pad(button))return pad?"请按手柄键":"请按键盘或鼠标键";
        if(!pad&&action==StudyAction.Slow&&button==layout.Page)button=SButton.None;
        if(!Allowed(pad,action,button))return pad&&action==StudyAction.Toggle?"查词可用摇杆按下、肩键或扳机":"此键已保留，请换键";
        if(button==options.PreviewKey||button==options.ToggleKey)return "练习或总开关已使用此键";
        var other=layout.Match(button);
        if(other!=StudyAction.None&&other!=action&&!Allowed(pad,other,layout.Get(action)))return "请先修改占用此键的操作";
        var updated=layout.Bind(action,button);
        if(updated.Toggle!=layout.Toggle&&GameUses(updated.Toggle))return "游戏已使用此键，请换键";
        result=current.With(pad,updated);
        return other!=StudyAction.None&&other!=action?"已交换两个按键":"按键已设置";
    }

    // Options.isKeyInUse builds a list. Check on menu changes and actual input, never during drawing.
    internal static bool GameUses(SButton key)
    {
        if(Game1.game1==null||Game1.options is not { } options)return false;
        if(key.TryGetKeyboard(out var k))return options.isKeyInUse(k)||options.doesInputListContain(options.cancelButton,k);
        return false;
    }

    // Keep the opening button usable to close. If the trigger/bumper belongs to
    // this menu, exchange its study function with R3 for this menu only.
    internal static StudyBindings MenuPad(StudyBindings keys,bool chest=false)
    {
        if(keys.Gamepad.Toggle is SButton.RightStick or SButton.LeftStick||
           chest&&keys.Gamepad.Toggle is SButton.LeftTrigger or SButton.RightTrigger)return keys;
        return keys.With(true,keys.Gamepad.Bind(StudyAction.Toggle,SButton.RightStick));
    }

    internal static StudyBindings ForMenu(ModOptions options,IClickableMenu? menu,bool practice=false)
    {
        var keys=options.Bindings;
        bool native=practice||menu is DialogueBox {isQuestion:false}||menu is Billboard board&&Board.Daily(board);
        if(!native)keys=MenuPad(keys,menu is ItemGrabMenu {context:Chest});
        var key=keys.Keyboard.Toggle;
        if(GameUses(key)||key==options.ToggleKey||key==options.PreviewKey||Hotkey(menu,key)){
            var fallback=CanUseMenuKey(options,menu)?options.MenuKey:SButton.None;
            keys=keys.With(false,keys.Keyboard with{Toggle=fallback});
        }
        return keys;
    }
    internal static bool HasMenuKey(ModOptions options)=>options.MenuKey!=options.ToggleKey&&
        options.MenuKey!=options.PreviewKey&&Allowed(false,StudyAction.Toggle,options.MenuKey)&&
        options.Bindings.Keyboard.Match(options.MenuKey)==StudyAction.None;
    private static bool CanUseMenuKey(ModOptions options,IClickableMenu? menu)=>
        HasMenuKey(options)&&!GameUses(options.MenuKey)&&!Hotkey(menu,options.MenuKey);
    private static bool Hotkey(IClickableMenu? menu,SButton button)
    {
        if(menu is DialogueBox {isQuestion:true,responses:{ } responses}&&button.TryGetKeyboard(out var key))
            foreach(var answer in responses)if(answer.hotkey==key)return true;
        return false;
    }
    internal static bool Opens(SButton button,ModOptions options,StudyBindings keys,IClickableMenu? menu)
    {
        if(button==SButton.None)return false;
        if(button==keys.Gamepad.Toggle)return options.ControllerEnabled;
        // A player can edit the game's bindings or answer a new question without
        // replacing the parent menu object.
        if(button==keys.Keyboard.Toggle)return !(menu is GameMenu&&GameUses(button))&&!Hotkey(menu,button);
        return button==options.MenuKey&&CanUseMenuKey(options,menu);
    }
    internal static StudyAction Resolve(SButton button,ModOptions options,IInputHelper? input=null,StudyBindings? active=null,bool passive=false)
    {
        if(button==SButton.None)return StudyAction.None;
        bool pad=Pad(button);
        if(pad&&!options.ControllerEnabled)return StudyAction.None;
        var keys=(active??options.Bindings).For(pad);
        var action=keys.Match(button);
        if(action==StudyAction.Page&&keys.Slow==SButton.None&&Shift(input))return StudyAction.Slow;
        // A key such as F7 may mean "favorite" inside lookup but still reads in hover mode.
        if(action!=StudyAction.None&&!(passive&&action==StudyAction.Favorite))return action;
        if(!pad&&button is not (SButton.Escape or SButton.Up or SButton.Down or SButton.Left or SButton.Right)){
            if(button==options.MenuKey)return StudyAction.Toggle;
            if(button==options.TranslationKey)return StudyAction.Translate;
            if(button==options.ReadKey){
                if(input!=null&&(input.IsDown(SButton.LeftControl)||input.IsDown(SButton.RightControl)))return StudyAction.Slow;
                return Shift(input)?StudyAction.Page:StudyAction.Word;
            }
        }
        return button switch{
            SButton.Escape or SButton.ControllerB or SButton.ControllerBack=>StudyAction.Back,
            SButton.DPadLeft or SButton.Left=>StudyAction.Left,
            SButton.DPadRight or SButton.Right=>StudyAction.Right,
            SButton.DPadUp or SButton.Up=>StudyAction.Up,
            SButton.DPadDown or SButton.Down=>StudyAction.Down,
            SButton.ControllerA or SButton.ControllerX or SButton.ControllerY or SButton.ControllerStart or SButton.Enter or SButton.Space
                or SButton.MouseLeft or SButton.MouseRight=>StudyAction.Block,
            _=>StudyAction.None
        };
    }
    internal static bool Shift(IInputHelper? input)=>input!=null&&(input.IsDown(SButton.LeftShift)||input.IsDown(SButton.RightShift));

    // The gramophone has fixed navigation even when study keys are reassigned.
    internal static SButton AlbumKey(ModOptions? options,bool undo)
    {
        bool Free(SButton key)=>key!=options?.ReadKey&&key!=options?.ToggleKey;
        if(undo)return Free(SButton.Z)?SButton.Z:Free(SButton.U)?SButton.U:SButton.I;
        return Free(SButton.F)?SButton.F:Free(SButton.G)?SButton.G:SButton.V;
    }
    internal static StudyAction Fixed(SButton button)=>button switch{
        SButton.LeftShoulder or SButton.PageUp=>StudyAction.Previous,
        SButton.RightShoulder or SButton.PageDown=>StudyAction.Next,
        SButton.DPadLeft or SButton.Left=>StudyAction.Left,
        SButton.DPadRight or SButton.Right=>StudyAction.Right,
        SButton.LeftTrigger=>StudyAction.Slow,
        _=>StudyAction.None
    };
}

// MonoGame reports scroll deltas without a trackpad gesture phase. Keep the
// first event of a same-direction burst and let the player reverse immediately.
internal struct MenuScroll
{
    private const int GapMs=140;
    private long lastEvent;
    private int sign;
    internal bool Accept(int delta)=>!System.OperatingSystem.IsMacOS()||StartsGesture(delta,System.Environment.TickCount64);
    internal bool StartsGesture(int delta,long now)
    {
        if(delta is >=-1 and <=1)return false; // Game1 right-stick tilt
        int next=delta>0?1:-1;
        bool first=sign!=next||now-lastEvent>=GapMs;
        sign=next;
        lastEvent=now;
        return first;
    }
}

// Both in-place dialogue and captured text use the same selection and phrase navigation.
internal sealed class Selection
{
    private int column;
    internal int Index {get;private set;}=-1;
    internal int Focus {get;private set;}=-1;
    internal bool Active=>Index>=0;
    private bool repeatPage;
    private int candidate=-1;
    private long hoverDue;

    // Moving from a word to a button often crosses another line. Only a deliberate
    // hover changes the selection. A direct click still acts on its word immediately.
    internal void Point(int index,long now)
    {
        if(candidate==index)return;
        candidate=index==Index?-1:index;
        hoverDue=now+100;
    }
    internal void CancelHover()=>candidate=-1;
    internal int Hovered=>candidate>=0&&System.Environment.TickCount64>=hoverDue?candidate:-1;
    // -1 reads the page. Passive dialogue hover can supply a word without locking input.
    internal int SpeechIndex(StudyAction action,int hovered=-1)
    {
        int word=Active?Index:hovered;
        repeatPage=action==StudyAction.Page||word<0||action==StudyAction.Slow&&repeatPage;
        return repeatPage?-1:word;
    }
    internal void Set(int index)
    {
        CancelHover();
        Index=Focus=index;
        column=int.MinValue;
        repeatPage=false;
    }
    internal bool Move(StudyAction action,Page page,int visible)
    {
        if(!page.Visible(Index,visible))return false;
        int old=Index;
        switch(action){
            case StudyAction.Left:
            case StudyAction.Right:
                column=int.MinValue;
                Index=page.StepWord(Index,action==StudyAction.Left?-1:1,visible);
                if(Index!=old)Focus=action==StudyAction.Left?page.Lookup(Index).Last:Index;
                break;
            case StudyAction.Up:
            case StudyAction.Down:
                Index=page.StepLine(Focus,action==StudyAction.Up?-1:1,visible,ref column,out int focus);
                Focus=focus;
                break;
            default:return false;
        }
        if(Index==old)return false;
        repeatPage=false;
        return true;
    }
}
