using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Quests;

namespace DewWords;

// The calendar and daily posting share a menu. Only the calendar creates day cells.
internal sealed class Board : IMetrics
{
    private readonly SpriteFont font;
    private readonly Dictionary<char,SpriteFont.Glyph> glyphs;
    private readonly Billboard menu;
    private readonly Quest quest;
    private readonly string? description;
    private readonly int x,y;
    public Page? Sheet {get;}
    public string? Translate()=>QuestTranslation.Resolve(quest);
    public int Top=>y+256;
    public int Height=>font.LineSpacing;
    public static bool Daily(Billboard box)=>box.GetType()==typeof(Billboard)&&box.calendarDays==null
        &&box.acceptQuestButton!=null&&box.GetChildMenu()==null;
    public bool Current(IClickableMenu? m)=>m==menu&&Daily(menu)&&Game1.questOfTheDay==quest
        &&x==menu.xPositionOnScreen&&y==menu.yPositionOnScreen&&font==Game1.dialogueFont&&description==VisibleBody(quest);
    // RenderedActiveMenu runs after the native draw populated these fields.
    // Avoid re-running reloadObjective or generating random quest data.
    private static string? VisibleBody(Quest q)=>string.IsNullOrEmpty(q._currentObjective)?null:q._questDescription;
    public Board(Billboard box,Quest source,SpriteFont face,Lexicon lex)
    {
        menu=box;quest=source;font=face;
        x=box.xPositionOnScreen;y=box.yPositionOnScreen;
        glyphs=face.GetGlyphs();
        description=VisibleBody(source);
        if(string.IsNullOrWhiteSpace(description))return;
        // Match Billboard.draw, which wraps using the dialogue SpriteFont, not SpriteText.
        string text=Game1.parseText(description,face,640).Replace("\r","");
        if(!string.IsNullOrWhiteSpace(text))Sheet=new Page(text,x+352,Top,640,this,lex);
    }
    public bool Wrap(string s,int i,int x,int width)=>false;
    public float Step(string s,int i)
    {
        if(!glyphs.TryGetValue(s[i],out var g)&&!glyphs.TryGetValue(font.DefaultCharacter??'?',out g))return 0;
        float left=i==0||s[i-1]=='\n'?Math.Max(0,g.LeftSideBearing):font.Spacing+g.LeftSideBearing;
        return left+g.Width+g.RightSideBearing;
    }
}
