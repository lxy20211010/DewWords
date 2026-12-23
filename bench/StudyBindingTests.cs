using System;
using System.Runtime.Serialization;
using DewWords;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

sealed partial class Check
{
    static void StudyBindingTests()
    {
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        var options=new ModOptions();
        var defaults=options.Bindings;
        var original=Game1.options;
        Game1.options=Empty<Options>();
        try{
            Game1.options.setControlsToDefault();
            foreach(var button in Enum.GetValues<SButton>())
                CheckThat(StudyControls.Pad(button)==button.TryGetController(out _),"SMAPI device classification "+button);
            CheckThat(!StudyControls.GameUses(SButton.Q)&&StudyControls.GameUses(SButton.E),"default control check");
            CheckThat(StudyControls.Resolve(SButton.MouseLeft,options)==StudyAction.Word&&
                StudyControls.Resolve(SButton.MouseRight,options)==StudyAction.Translate&&
                StudyControls.Resolve(SButton.Space,options)==StudyAction.Page,"mouse and Space defaults");

            var dialogue=Empty<DialogueBox>();
            var letter=Empty<LetterViewerMenu>();
            var chest=Empty<ItemGrabMenu>();chest.context=Empty<Chest>();
            var inventory=Empty<GameMenu>();
            StudyBindings Bind(bool pad,StudyAction action,SButton button){
                StudyControls.Assign(options,defaults,pad,action,button,out var edited);
                return edited;
            }
            foreach(var reserved in new[]{SButton.Escape,SButton.E,SButton.MouseLeft,SButton.MouseRight,SButton.A,
                SButton.Delete,SButton.Up,SButton.Space,SButton.F6,SButton.F8,SButton.ControllerB,SButton.ControllerStart,
                SButton.ControllerBack,SButton.ControllerA,SButton.DPadRight,SButton.LeftThumbstickUp})
                CheckThat(ReferenceEquals(Bind(StudyControls.Pad(reserved),StudyAction.Toggle,reserved),defaults),"reserved "+reserved);
            foreach(bool pad in new[]{true,false})
                foreach(var action in StudyControls.Actions)
                    foreach(var button in Enum.GetValues<SButton>()){
                        var changed=Bind(pad,action,button);
                        CheckThat(StudyControls.Valid(changed),"invalid assignment "+button);
                        if(ReferenceEquals(changed,defaults))continue;
                        var resolved=StudyControls.Resolve(button,options,null,changed);
                        if(action==StudyAction.Slow&&!pad&&button==defaults.Keyboard.Page)
                            CheckThat(changed.Keyboard.Slow==SButton.None,"restore slow chord");
                        else CheckThat(resolved==action,"unreachable binding "+button);
                    }
            options.Bindings=Bind(true,StudyAction.Toggle,SButton.LeftTrigger);
            foreach(var menu in new IClickableMenu[]{inventory,letter,Empty<ShopMenu>(),Empty<QuestLog>(),Empty<SpecialOrdersBoard>()}){
                var layout=StudyControls.ForMenu(options,menu);
                CheckThat(layout==defaults&&!StudyControls.Opens(SButton.LeftTrigger,options,layout,menu)
                    &&StudyControls.Opens(SButton.RightStick,options,layout,menu)
                    &&StudyControls.Resolve(SButton.LeftTrigger,options,null,layout)==StudyAction.Slow
                    &&StudyControls.Resolve(SButton.RightStick,options,null,layout)==StudyAction.Toggle,"temporary trigger fallback");
            }
            foreach(var menu in new IClickableMenu[]{dialogue,chest}){
                var layout=StudyControls.ForMenu(options,menu);
                CheckThat(StudyControls.Opens(SButton.LeftTrigger,options,layout,menu)
                    &&StudyControls.Resolve(SButton.RightStick,options,null,layout)==StudyAction.Slow,"safe LT and R3 swap");
            }
            options.Bindings=Bind(true,StudyAction.Toggle,SButton.LeftShoulder);
            CheckThat(StudyControls.ForMenu(options,chest)==defaults,"do not take chest bumper");
            foreach(var key in new[]{SButton.LeftTrigger,SButton.RightTrigger,SButton.LeftShoulder,SButton.RightShoulder}){
                var user=Bind(true,StudyAction.Toggle,key);
                foreach(var action in StudyControls.Actions){
                    if(action==StudyAction.Toggle)continue;
                    var edited=user.With(true,user.Gamepad.Bind(action,SButton.RightStick));
                    options.Bindings=edited;
                    var actual=StudyControls.ForMenu(options,inventory);
                    CheckThat(StudyControls.Valid(actual)&&actual.Gamepad.Toggle==SButton.RightStick&&
                        StudyControls.Resolve(key,options,null,actual)==action&&
                        !StudyControls.Opens(key,options,actual,inventory)&&
                        ReferenceEquals(options.Bindings,edited)&&ReferenceEquals(StudyControls.ForMenu(options,dialogue),edited),
                        "temporary R3 swap must preserve other actions and the player's layout");
                }
            }
            options.Bindings=Bind(true,StudyAction.Toggle,SButton.LeftStick);
            CheckThat(StudyControls.ForMenu(options,inventory).Gamepad.Toggle==SButton.LeftStick,"L3 remains available");
            options.ControllerEnabled=false;
            CheckThat(!StudyControls.Opens(SButton.LeftStick,options,options.Bindings,inventory),"pad disabled");
            options.Bindings=defaults;
            dialogue.isQuestion=true;
            dialogue.responses=new[]{new Response("yes","Yes"){hotkey=Keys.Q}};
            CheckThat(StudyControls.ForMenu(options,dialogue).Keyboard.Toggle==SButton.F10,"response hotkey");
            Game1.options.cancelButton=new[]{new InputButton(Keys.Q)};
            var fallback=StudyControls.ForMenu(options,inventory);
            CheckThat(fallback.Keyboard.Toggle==SButton.F10&&!StudyControls.Opens(SButton.Q,options,fallback,inventory)
                &&StudyControls.Opens(SButton.F10,options,fallback,inventory),"custom game binding fallback");
            options.Bindings=Bind(false,StudyAction.Word,SButton.F10);
            CheckThat(StudyControls.ForMenu(options,inventory).Keyboard.Toggle==SButton.None,"keep F10 available for speech");
            options.Bindings=defaults;
            foreach(var key in new[]{options.PreviewKey,options.ToggleKey,SButton.Q,SButton.E}){
                options.MenuKey=key;
                var layout=StudyControls.ForMenu(options,inventory);
                CheckThat(layout.Keyboard.Toggle==SButton.None&&!StudyControls.Opens(key,options,layout,inventory),
                    "unavailable backup must not take another shortcut");
            }
            CheckThat(defaults==new StudyBindings(),"immutable defaults");
            Console.WriteLine("Binding safety: all SMAPI buttons, vanilla controls, custom game key, question and menu fallbacks OK");
        }finally{Game1.options=original;}
    }
}
