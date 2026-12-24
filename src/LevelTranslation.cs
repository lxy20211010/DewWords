using System;
using System.Collections.Generic;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    private string? LevelText(string key,IClickableMenu? menu,bool item)
    {
        bool upgrade=menu is LevelUpMenu;
        if(!upgrade&&menu is not SkillsPage&&!(menu is GameMenu game&&game.currentTab==GameMenu.skillsTab))return null;
        if(item&&upgrade)return null;

        // The same English word can be a farmer rank or a profession. Only
        // skills tooltips and the level-up chooser use the profession label.
        if(item&&key[0]=='+')return SkillBonus(key);
        if(!upgrade&&!item&&FarmerRank(key) is string rank)return rank;
        string table=upgrade?"#level":item?"#skillTip":"#skills";
        if(!tables.TryGetValue(table,out var labels)){
            labels=LevelLabels(upgrade,item);
            tables[table]=labels;
        }
        if(labels.TryGetValue(key,out string? text))return text;
        return upgrade?LearnedRecipe(key,false)??LearnedRecipe(key,true):null;
    }

    // Inventory and Skills both use Farmer.getTitle, which can differ from profession names.
    private string? FarmerRank(string text)
    {
        if(!tables.TryGetValue("#ranks",out var ranks)){
            var code=Pair("Strings/StringsFromCSFiles");
            ranks=new(StringComparer.Ordinal);
            for(int i=2016;i<=2032;i++){
                string id="Farmer.cs."+i;
                if(code.English.TryGetValue(id,out var en)&&code.Chinese.TryGetValue(id,out var zh))Add(ranks,en,zh);
            }
            tables["#ranks"]=ranks;
        }
        return ranks.GetValueOrDefault(text);
    }

    private Dictionary<string,string?> LevelLabels(bool upgrade,bool item)
    {
        var labels=new Dictionary<string,string?>(StringComparer.Ordinal);
        var ui=Pair("Strings/UI");
        var code=Pair("Strings/StringsFromCSFiles");
        if(!upgrade){
            const string board="CommunityCenter_AreaName_BulletinBoard";
            var places=Pair("Strings/Locations");
            if(places.English.TryGetValue(board,out var title)&&places.Chinese.TryGetValue(board,out var translated))
                Add(labels,title,translated);
        }
        if(upgrade||item){
            foreach(var (id,en) in ui.English){
                if(!id.StartsWith("LevelUp_",StringComparison.Ordinal)||!ui.Chinese.TryGetValue(id,out var zh))continue;
                Add(labels,en,zh);
                // The chooser draws each explicit line separately. SkillsPage joins them.
                if(!upgrade||!en.Contains('\n')||!id.StartsWith("LevelUp_ProfessionDescription_",StringComparison.Ordinal))continue;
                var a=en.Split('\n');var b=zh.Split('\n');
                if(a.Length==b.Length)
                    for(int i=0;i<a.Length;i++)Add(labels,a[i],b[i]);
            }
        }
        if(upgrade){
            // Farmer.getSkillDisplayNameFromIndex uses these five non-luck resource IDs.
            foreach(int number in new[]{1991,1992,1993,1994,1996}){
                string id="Farmer.cs."+number;
                if(!code.English.TryGetValue(id,out var en)||!code.Chinese.TryGetValue(id,out var zh))continue;
                for(int level=1;level<=10;level++)
                    Add(labels,string.Format(ui.English["LevelUp_Title"],level,en),string.Format(ui.Chinese["LevelUp_Title"],level,zh));
            }
        }else if(!item){
            const string house="Inventory_PortraitHover_Level";
            for(int level=1;level<=4;level++)
                Add(labels,string.Format(ui.English[house],level),string.Format(ui.Chinese[house],level));
        }
        return labels;
    }

    private string? LearnedRecipe(string key,bool cooking)
    {
        var ui=Pair("Strings/UI");
        const string format="LevelUp_NewRecipe";
        string id=cooking?"LearnedRecipe_cooking":"LearnedRecipe_crafting";
        string pattern=string.Format(ui.English[format],ui.English[id],"{0}");
        if(!Unwrap(key,pattern,out string name))return null;
        string? zh=Index("Objects").GetValueOrDefault(name);
        if(zh==null&&!cooking)zh=Index("BigCraftables").GetValueOrDefault(name);
        return zh==null?null:string.Format(ui.Chinese[format],ui.Chinese[id],zh);
    }

    private string? SkillBonus(string key)
    {
        int end=key.IndexOf(' ');
        if(end<2||!int.TryParse(key.AsSpan(1,end-1),out int amount)||amount<=0)return null;
        var pair=Pair("Strings/StringsFromCSFiles");
        string Format(Dictionary<string,string> source,int number)=>string.Format(source["SkillsPage.cs."+number],amount);
        // Farming draws both tool bonuses as one field. Never merge unequal amounts.
        if(key==Key(Format(pair.English,11592)+"\n"+Format(pair.English,11594)))
            return Format(pair.Chinese,11592)+"\n"+Format(pair.Chinese,11594);
        for(int n=11592;n<=11602;n+=2)
            if(key==Format(pair.English,n))return Format(pair.Chinese,n);
        return null;
    }
}
