using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace DewWords;

// Both page sizes are painted into one sheet. Cache text positions only for the visible spread.
internal sealed class ManualView
{
    private const int Ink=0x562e23,Green=0x355b32,Rust=0x973e24;
    private readonly record struct Run(string Text,int X,int Y,int Size,int Color);
    private readonly List<Run> runs=new(20);
    private readonly Artwork art;
    private readonly ModOptions options;
    private readonly record struct Shortcuts(string Toggle,string Word,string Page,string Slow,string Translate,
        string Previous,string Next,string Favorite);
    private readonly Shortcuts keyboard,gamepad,menuPad;
    private readonly string preview,toggle,fallback,albumSave,albumUndo;
    private readonly string? swap;
    private static readonly string[] Pages={"1 / 8","2 / 8","3 / 8","4 / 8","5 / 8","6 / 8","7 / 8","8 / 8"};
    private int scale;
    private bool spread;
    internal int Page {get;private set;}
    internal bool Pad {get;private set;}
    internal Area Bounds {get;private set;}
    internal Area Close {get;private set;}
    internal Area Previous {get;private set;}
    internal Area Next {get;private set;}
    internal Rectangle Source {get;private set;}

    internal ManualView(Artwork art,ModOptions options,bool pad,int width,int height)
    {
        this.art=art;this.options=options;Pad=pad;
        preview=options.PreviewKey.ToString();
        toggle=options.ToggleKey.ToString();
        albumSave=StudyControls.AlbumKey(options,false).ToString();
        albumUndo=StudyControls.AlbumKey(options,true).ToString();
        fallback=StudyControls.HasMenuKey(options)?"试试 "+options.MenuKey:"在设置里改键";
        var keys=options.Bindings;
        keyboard=Labels(keys,false);
        gamepad=Labels(keys,true);
        var menu=StudyControls.MenuPad(keys);
        menuPad=gamepad;
        if(menu!=keys){
            menuPad=Labels(menu,true,StudyControls.MenuPad(keys,true));
            var other=keys.Gamepad.Match(menu.Gamepad.Toggle);
            swap=StudyControls.Label(menu,true,StudyAction.Toggle)+" 查词";
            if(other!=StudyAction.None)swap+="  "+StudyControls.Label(menu,true,other)+" "+StudyControls.ActionName(other);
        }
        Resize(width,height);

        // Resolve labels once per opening. The record player and book keep their own controls.
        Shortcuts Labels(StudyBindings bindings,bool controller,StudyBindings? chest=null)
        {
            string Key(StudyAction action)
            {
                string label=StudyControls.Label(bindings,controller,action);
                if(chest!=null&&chest.Gamepad.Get(action)!=bindings.Gamepad.Get(action))
                    label+=" (宝箱 "+StudyControls.Label(chest,true,action)+")";
                return label;
            }
            return new(Key(StudyAction.Toggle),Key(StudyAction.Word),Key(StudyAction.Page),
                Key(StudyAction.Slow),Key(StudyAction.Translate),(controller?"":"滚轮上或 ")+Key(StudyAction.Previous),
                (controller?"":"滚轮下或 ")+Key(StudyAction.Next),Key(StudyAction.Favorite));
        }
    }
    internal void Resize(int width,int height)
    {
        scale=width>=1536&&height>=880?3:width>=604&&height>=384?2:1;
        spread=width>=432*scale+16&&height>=242*scale+16;
        Source=spread?new(0,0,432,242):new(0,242,294,184);
        int w=Source.Width*scale,h=Source.Height*scale;
        Bounds=new((width-w)/2,(height-h)/2,w,h);
        Close=Button(Source.Width-16,12);
        Previous=Button(spread?245:27,Source.Height-32);
        Next=Button(Source.Width-32,Source.Height-32);
        Layout();
    }
    private Area Button(int x,int y)=>new(Bounds.X+(x-12)*scale,Bounds.Y+(y-12)*scale,24*scale,24*scale);
    internal void Turn(int step,bool pad)
    {
        Page=(Page+step+Pages.Length)%Pages.Length;
        Pad=pad;
        Layout();
    }
    private void Layout()
    {
        runs.Clear();
        var keys=Pad?(Page==4?menuPad:gamepad):keyboard;
        int start=spread?237:21,end=Source.Width-24;
        int y=spread?51:38;
        void Put(string text,int x,int top,int size,int color)=>runs.Add(new(text,x,top,size,color));
        void Center(string text,int mid,int top,int size,int color)=>
            Put(text,mid-art.Length(text,size)/2,top,size,color);
        void Heading(string title,string lead,string note,string example,string tip)
        {
            if(spread){
                Center("谷语使用手册",114*scale,19*scale,2*scale,Green);
                Center(lead,114*scale,124*scale,2*scale,Rust);
                Center(note,114*scale,155*scale,scale,Ink);
                Center(example,114*scale,181*scale,scale,Green);
                Center(tip,102*scale,201*scale,scale,Ink);
            }
            else Put("谷语手册",start*scale,14*scale,scale,Rust);
            Put(title,(spread?start:94)*scale,(spread?20:14)*scale,scale,Ink);
            Center(Page==3?"快捷键":Pad?"手柄":"键鼠",(end-24)*scale,(spread?20:14)*scale,scale,Green);
        }
        void Row(string key,string meaning)
        {
            // Long custom button names get a smaller label, without shortening the actual binding.
            int right=(end-2)*scale,space=right-start*scale-art.Length(meaning,scale)-5*scale;
            int len=art.Length(key,1);
            int size=Math.Clamp(space/Math.Max(1,len),1,scale);
            if(len*size>space&&spread){
                Put(key,start*scale,(y-6)*scale,1,Green);
                Put(meaning,right-art.Length(meaning,scale),(y+6)*scale,scale,Ink);
            }else{
                Put(key,start*scale,y*scale+8*(scale-size),size,Green);
                Put(meaning,right-art.Length(meaning,scale),y*scale,scale,Ink);
            }
            y+=spread?25:19;
        }
        switch(Page){
            case 0:
                Heading("对话查词","drop off","顺路把东西送到某处","Could you drop off two eggs?","能帮我送两个鸡蛋吗？");
                Row(keys.Toggle switch{"R3"=>"R3 按下右摇杆","L3"=>"L3 按下左摇杆",_=>keys.Toggle},"切换查词");
                if(Pad){
                    Row("十字键左右","换词或短语");
                    Row("十字键上下","换行");
                }else{
                    Row("鼠标悬停","查看词或短语");
                    Row("方向键","选词或换行");
                }
                Row(keys.Translate,"翻译或翻页");
                Row(Pad?"B":"Esc","先收起翻译再返回");
                break;
            case 1:
                Heading("听力练习","water","作动词时可以表示浇水","I'll water the crops.","我会给庄稼浇水。");
                Row(keys.Word,"朗读当前词");
                Row(keys.Page,"朗读整页");
                Row(keys.Slow,"慢读上次内容");
                Row("听完整页后","慢读整页");
                Row("换词后","慢读当前词");
                break;
            case 2:
                Heading("留声机","单词本","最近收藏的词句排在前面","过夜后再看昨日常查","词和句各最多三条。");
                Row(Pad?"LB/RB":"Tab 或 PgUp/PgDn","切换主页");
                Row(Pad?"十字键左右":"左右","切换词和句");
                Row(Pad?"十字键上下":"上下或滚轮","选择并展开");
                Row(Pad?"A":"Enter 或空格","朗读");
                Row(Pad?"LT":"Shift+Space","慢读");
                break;
            case 3:
                Heading("练习与开关","小贴士","主标题页也能打开练习","也可用鼠标点击","左上角的查词提示。");
                Row(preview,"打开练习");
                Row(keys.Toggle,"切换查词");
                if(!Pad)Row("查词键冲突",fallback);
                else if(swap!=null)Row("冲突时",swap);
                else Row("再按查词键","退出查词");
                Row(toggle,"开关谷语");
                Row(Pad?"Y":"H","留声机里看手册");
                break;
            case 4:
                Heading("菜单查词","阅读框","指向物品或打开信件","背包和宝箱也能查词。","有多页文字时可以翻页。");
                Row(keys.Toggle,"切换查词");
                Row(Pad?"十字键":"鼠标或方向键","选词");
                Row(keys.Previous,"上一页");
                Row(keys.Next,"下一页");
                Row(keys.Translate,"整段翻译");
                break;
            case 5:
                Heading("谷语设置","留声机","调节朗读音量和语速","开关拾取中文和查词提示","保存后立即生效。");
                Row(Pad?"X":"O","留声机里打开设置");
                Row("上下","选择项目");
                Row("左右","调节");
                Row(Pad?"A":"Enter","试听");
                Row(Pad?"B":"Esc","保存返回");
                break;
            case 6:
                Heading("按键设置","改键","手柄和键鼠分别设置","只恢复当前设备的按键","回到设置页再保存。");
                Row(Pad?"X":"O","设置里改键");
                Row(Pad?"十字键左右":"左右","切换设备");
                Row(Pad?"十字键上下":"上下","选择动作");
                Row(Pad?"A":"Enter","再按新键");
                Row("恢复默认",Pad?"按两次 A":"按两次 Enter");
                break;
            default:
                Heading("收藏词句","我的收藏","查词时选中想收藏的词","打开翻译可收藏所在句","也可以点星星。");
                Row(keys.Favorite,"查词时收藏词");
                Row(keys.Favorite,"翻译时收藏句");
                Row("打开留声机","查看单词本");
                Row(Pad?"RT":albumSave,"收藏或取消");
                Row(Pad?"L3":albumUndo,"撤销上次取消");
                break;
        }
        int center=(start+end)/2*scale;
        if(spread)Center(Pages[Page],center,201*scale,scale,Rust);
        else Center(Pages[Page],58*scale,144*scale,scale,Rust);
        string help=!options.VoiceEnabled&&Page is 1 or 2?(Pad?"语音已关闭  B 返回":"语音已关闭  Esc 返回"):
            !Pad&&Page==1?"查词时可直接点击按钮  Esc 返回":
            Pad?"左右或 LB/RB 翻页  B 返回":"左右或滚轮翻页  Esc 返回";
        Center(help,spread?center:center+20*scale,(spread?177:144)*scale,scale,Rust);
    }
    internal void Draw(IBlit b)
    {
        foreach(var r in runs)
            art.Text(b,r.Text,Bounds.X+r.X,Bounds.Y+r.Y,r.Size,r.Color);
    }
}
