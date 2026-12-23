using System;
using System.IO;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class MenuTimeTests
{
    private sealed class EmptyServices:IServiceProvider { public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    public static void Run(string gameDir)
    {
        using var local=new LocalizedContentManager(new EmptyServices(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        var previous=Game1.content;
        try{
            Game1.content=local;
            Check();
        }finally{Game1.content=previous;}
    }

    private static void Check()
    {
        var tr=new MenuTranslation();
        var board=Empty<SpecialOrdersBoard>();
        var journal=Empty<QuestLog>();
        var shop=Empty<ShopMenu>();
        var calendar=Empty<Billboard>();
        calendar.calendarDays=new();
        var animal=Empty<AnimalQueryMenu>();
        int count=0;
        void Expect(IClickableMenu menu,string source,string? expected,bool item=false)
        {
            if(tr.Resolve(source,menu,item)!=expected)
                throw new Exception($"Unexpected translation in {menu.GetType().Name}, case {count+1}");
            count++;
        }
        foreach(var menu in new IClickableMenu[]{board,journal,Empty<CarpenterMenu>()}){
            Expect(menu,"1 Day","1 天");
            Expect(menu,"7 Days","7 天");
            Expect(menu,"14\nDays","14 天");
            foreach(var invalid in new[]{"7 Day","1 Days","-7 Days","0.7 Days","07 Days","7 Days left","in 7 Days"})
                Expect(menu,invalid,null);
            Expect(menu,"7 Days",null,true);
        }
        Expect(shop,"7 Days",null);
        Expect(journal,"Final Day","最后一天");
        Expect(calendar,"Year 8","第 8 年");
        Expect(calendar,"Lewis' Birthday","刘易斯的生日");
        Expect(calendar,"Shane's Birthday","谢恩的生日");
        Expect(calendar,"Shane's Birthday","谢恩的生日",true);
        Expect(calendar,"Unknown's Birthday",null);
        Expect(animal,"Age: 1 month (Baby)","年龄：1 个月（宝宝）");
        Expect(animal,"Age: 12 months","年龄：12 个月");
        Expect(animal,"Age: 1 months",null);
        Expect(shop,"Year 8",null);
        Expect(shop,"Age: 12 months",null);

        // Compare complete texts against the installed files, including automatic word wraps.
        void Pair(IClickableMenu menu,string file,params string[] ids)
        {
            var pair=new OfficialText("Strings/"+file);
            foreach(string id in ids)
                Expect(menu,pair.English[id].Replace(' ','\n'),pair.Chinese[id].Trim());
        }
        Pair(board,"UI","ChooseOne","AcceptQuest");
        Pair(board,"SpecialOrderStrings","Gunther_Name","Gunther_Text","Wizard2_Name","Wizard2_Text");
        Pair(shop,"Tools","FishingRod_Bamboo_Name","FishingRod_Training_Name","FishingRod_Fiberglass_Name",
            "FishingRod_Iridium_Name","FishingRod_Description");
        Pair(shop,"StringsFromCSFiles","Tool.cs.14307","ShopMenu.cs.11477");
        Pair(shop,"Furniture","LargeFishTank");

        var orders=new OfficialText("Strings/SpecialOrderStrings");
        foreach(var (id,slot,field) in new[]{
            ("Clint_Text","{Monster:LocalizedName}","Clint_RE_Monster_1_LocalizedName"),
            ("Clint_Objective_0_Text","{Monster:LocalizedName}","Clint_RE_Monster_2_LocalizedName"),
            ("Gus_Text","{Greeting}","Gus_RE_Greeting_0"),
            ("Demetrius2_Text","{FishType:Text}","Demetrius2_RE_FishType_2_Text")}){
            string source=orders.English[id].Replace(slot,orders.English[field]);
            string expected=orders.Chinese[id].Replace(slot,orders.Chinese[field]).Trim();
            Expect(board,source,expected);
            Expect(journal,source,expected);
            Expect(board,source+"!",null);
        }
        tr.Clear();
        Expect(board,"7 Days","7 天");
        Expect(Empty<ItemListMenu>(),"Total Value: 250g","总价值：250 金");
        var collection=Empty<CollectionsPage>();
        Expect(collection,"Number Caught: 2\nBiggest Catch: 10 in.","捕获的数量：2\n最大捕获尺寸：25 厘米",true);
        Expect(collection,"Biggest Catch: 11 in.","最大捕获尺寸：28 厘米",true);
        Expect(collection,"Number Found: -2",null,true);
        Expect(collection,"Biggest Catch: 10 cm.",null,true);
        Expect(shop,"Biggest Catch: 10 in.",null,true);
        Pair(Empty<BuildingPaintMenu>(),"UI","Carpenter_ChangeAppearance");
        Pair(Empty<CarpenterMenu>(),"UI","Carpenter_ChangeAppearance");
        Pair(Empty<PondQueryMenu>(),"UI","PondQuery_ChangeNetting");
        Pair(Empty<ChooseFromIconsMenu>(),"1_6_Strings","ChooseOne");
        Pair(Empty<SkillsPage>(),"Locations","CommunityCenter_AreaName_BulletinBoard");
        var items=new OfficialText("Strings/Objects");
        string Fish(System.Collections.Generic.Dictionary<string,string> data)=>data["Sturgeon_Name"]+"\n\n"+data["Sturgeon_Description"]+"\n\n";
        Expect(collection,Fish(items.English).Replace(' ','\n')+"Number Caught: 1",Fish(items.Chinese)+"捕获的数量：1",true);
        Console.WriteLine($"Menu labels, calendar, order variants, fish shop and rejection tests: {count} OK.");
    }
}
