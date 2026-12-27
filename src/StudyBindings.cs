using StardewModdingAPI;

namespace DewWords;

// The two layouts are immutable so the settings screen can stage edits without
// changing live controls or the comparison used for SMAPI's settings backup.
public sealed record StudyBindings
{
    internal static readonly StudyBindings Default=new();
    public StudyKeys Keyboard {get;init;}=new();
    public StudyKeys Gamepad {get;init;}=new(){
        Toggle=SButton.RightStick,Word=SButton.ControllerX,Page=SButton.ControllerY,
        Slow=SButton.LeftTrigger,Translate=SButton.RightTrigger,
        Previous=SButton.LeftShoulder,Next=SButton.RightShoulder,Favorite=SButton.ControllerA
    };

    internal StudyKeys For(bool pad)=>pad?Gamepad:Keyboard;
    internal StudyBindings With(bool pad,StudyKeys layout)=>pad?this with{Gamepad=layout}:this with{Keyboard=layout};
    internal StudyBindings Reset(bool pad)=>With(pad,Default.For(pad));
}

public sealed record StudyKeys
{
    public SButton Toggle {get;init;}=SButton.Q;
    public SButton Word {get;init;}=SButton.MouseLeft;
    public SButton Page {get;init;}=SButton.Space;
    // None for keyboard slow replay follows the page button with Shift held.
    public SButton Slow {get;init;}
    public SButton Translate {get;init;}=SButton.MouseRight;
    public SButton Previous {get;init;}=SButton.PageUp;
    public SButton Next {get;init;}=SButton.PageDown;
    public SButton Favorite {get;init;}=SButton.F;

    internal SButton Get(StudyAction action)=>action switch{
        StudyAction.Toggle=>Toggle,StudyAction.Word=>Word,StudyAction.Page=>Page,
        StudyAction.Slow=>Slow,StudyAction.Translate=>Translate,StudyAction.Previous=>Previous,
        StudyAction.Next=>Next,StudyAction.Favorite=>Favorite,_=>SButton.None
    };
    internal StudyAction Match(SButton button)
    {
        if(button==SButton.None)return StudyAction.None;
        foreach(var action in StudyControls.Actions)
            if(Get(action)==button)return action;
        return StudyAction.None;
    }
    private StudyKeys Set(StudyAction action,SButton key)=>action switch{
        StudyAction.Toggle=>this with{Toggle=key},StudyAction.Word=>this with{Word=key},
        StudyAction.Page=>this with{Page=key},StudyAction.Slow=>this with{Slow=key},
        StudyAction.Translate=>this with{Translate=key},StudyAction.Previous=>this with{Previous=key},
        StudyAction.Next=>this with{Next=key},StudyAction.Favorite=>this with{Favorite=key},_=>this
    };
    internal StudyKeys Bind(StudyAction action,SButton key)
    {
        var other=Match(key);
        var updated=Set(action,key);
        return other==StudyAction.None?updated:updated.Set(other,Get(action));
    }
}
