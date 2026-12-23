using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Quests;
using DewWords;

internal static class V3Tests
{
    static T Empty<T>()=>(T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    public static void Run()
    {
        Check(ModEntry.UseMaleVoice(Gender.Male)&&!ModEntry.UseMaleVoice(Gender.Female)&&!ModEntry.UseMaleVoice(null)&&!ModEntry.UseMaleVoice(Gender.Undefined),"speaker dispatch");
        var lex=new Lexicon("src/assets/lex.bin");
        var menu=Empty<Billboard>();
        menu.xPositionOnScreen=24;menu.yPositionOnScreen=-90;
        menu.acceptQuestButton=Empty<ClickableComponent>();
        Check(Board.Daily(menu),"posting detected");
        menu.calendarDays=new();Check(!Board.Daily(menu),"calendar excluded");menu.calendarDays=null;
        var chars=Enumerable.Range(32,95).Select(i=>(char)i).ToList();
        var rects=chars.Select(c=>new Rectangle(0,0,12,26)).ToList();
        var widths=chars.Select(c=>new Vector3(0,c=='i'?5:12,0)).ToList();
        var font=new SpriteFont(null!,rects,rects,chars,28,0,widths,'?');
        var q=Empty<Quest>();
        Check(new Board(menu,q,font,lex).Sheet==null,"empty board");
        q._currentObjective="Deliver eggs";
        q._questDescription="Quail eggs wanted! Please bring them to the store before noon.";
        var player=typeof(Game1).GetField("_player",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        var previous=player.GetValue(null);
        var farmer=Empty<Farmer>();
        typeof(Farmer).GetField("netGender")!.SetValue(farmer,new Netcode.NetEnum<Gender>(Gender.Male));
        Page p;
        try{
            player.SetValue(null,farmer);
            p=new Board(menu,q,font,lex).Sheet!;
        }finally{player.SetValue(null,previous);}
        Check(p.Text.Contains('\n')&&p.Marks.Count>=9,"native wrapping");
        Check(p.Hit(377,167,999)==0&&p.Lookup(0).Meaning=="鹌鹑蛋","board phrase hit");
        Check(p.Marks[2].Box.X==376+(int)font.MeasureString("Quail eggs ").X,"sprite glyph positions");
        Check(p.Marks.Last().Box.Y==194,"second line y");
        var art=new Artwork("src/assets/type.bin",out _);
        foreach(var size in new[]{(320,200),(510,300),(1280,720),(2560,1440)}){
            var sink=new Check();
            var panel=new TranslationPanel(art,string.Concat(Enumerable.Repeat(TranslationPanel.Example,8)),size.Item1,size.Item2,size.Item2/2,true,"F9");
            int shown=0;
            do{
                sink.Cmd.Clear();panel.Draw(sink,art);shown++;
                foreach(var cmd in sink.Cmd)Check(cmd[4]>=0&&cmd[5]>=0&&cmd[4]+cmd[6]<=size.Item1&&cmd[5]+cmd[7]<=size.Item2,"translated panel overflow");
            }while(panel.Next()&&shown<100);
            Check(shown<100,"translation pagination");
        }
        Console.WriteLine("Board calendar/empty guards, actual parseText, quail eggs, native font X/Y, translation layouts, NPC genders OK");
    }
}
