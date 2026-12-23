using System;
using System.IO;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class LevelTranslationTests
{
    private sealed class Services:IServiceProvider { public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    public static void Run(string gameDir)
    {
        using var content=new LocalizedContentManager(new Services(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        var previous=Game1.content;
        try{Game1.content=content;Check();}
        finally{Game1.content=previous;}
    }

    private static void Check()
    {
        var tr=new MenuTranslation();
        var level=Empty<LevelUpMenu>();
        var skills=Empty<GameMenu>();
        skills.currentTab=GameMenu.skillsTab;
        var ui=new OfficialText("Strings/UI");
        var code=new OfficialText("Strings/StringsFromCSFiles");
        int count=0;
        void Expect(IClickableMenu menu,string text,string? expected,bool tip=false)
        {
            if(tr.Resolve(text,menu,tip)!=expected)
                throw new Exception($"Unexpected translation in {menu.GetType().Name}, level case {count+1}");
            count++;
        }

        foreach(var number in new[]{1991,1992,1993,1994,1996}){
            var name="Farmer.cs."+number;
            Expect(skills,code.English[name],code.Chinese[name],true);
            for(int n=1;n<=10;n++)
                Expect(level,string.Format(ui.English["LevelUp_Title"],n,code.English[name]),
                    string.Format(ui.Chinese["LevelUp_Title"],n,code.Chinese[name]));
        }
        foreach(var (id,en) in ui.English){
            if(!id.StartsWith("LevelUp_",StringComparison.Ordinal)||en.Contains('{')||id.EndsWith("_Luck",StringComparison.Ordinal))continue;
            string zh=ui.Chinese[id];
            Expect(level,en,zh);
            if(!id.StartsWith("LevelUp_Profession",StringComparison.Ordinal))continue;
            Expect(skills,en,zh,true);
            var a=en.Split('\n');var b=zh.Split('\n');
            for(int j=0;j<a.Length;j++)Expect(level,a[j].Replace(' ','\n'),b[j].Trim());
        }
        for(int n=1;n<=10;n++){
            string Bonus(bool zh,int field)=>string.Format(
                (zh?code.Chinese:code.English)["SkillsPage.cs."+field],field==11602?n*5:n);
            for(int field=11592;field<=11602;field+=2)
                Expect(skills,Bonus(false,field),Bonus(true,field),true);
            Expect(skills,Bonus(false,11592)+"\r\n"+Bonus(false,11594),
                Bonus(true,11592)+"\n"+Bonus(true,11594),true);
        }
        for(int i=2016;i<=2032;i++)Expect(skills,code.English["Farmer.cs."+i],code.Chinese["Farmer.cs."+i]);
        Expect(skills,"Level 4","等级 4");
        Expect(level,"New crafting recipe: Deluxe Worm Bin","新制造配方：高级虫饵盒");
        Expect(level,"New crafting recipe: Dressed Spinner","新制造配方：精装旋式鱼饵");
        Expect(level,"New crafting recipe: Barbed Hook","新制造配方：倒刺钩");
        Expect(level,"New cooking recipe: Moss Soup","新烹饪配方：苔藓汤");
        Expect(level,"New cooking recipe: Deluxe Worm Bin",null);
        Expect(level,"New crafting recipe: Unknown Mod Item",null);
        Expect(level,"Level 11 Fishing",null);
        Expect(level,"Level 8 Fishing",null,true);
        Expect(skills,"Level 8 Fishing",null);
        Expect(skills,"+1 Hoe Efficiency\n+2 Water Can Efficiency",null,true);
        tr.Clear();
        Expect(level,"Level 8 Fishing","钓鱼 8 级");
        Console.WriteLine($"Level-ups, profession lines and skill tooltips: {count} OK.");
    }
}
