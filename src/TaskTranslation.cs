using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Quests;
using GameLexicon=StardewValley.BellsAndWhistles.Lexicon;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    private static readonly Regex ShippingPrice=new(@"\A(.+) x([0-9]+)g(?: \.)*\z");
    private static readonly Regex BirthdayDate=new(@"\A(Spring|Summer|Fall|Winter) ([1-9]|1[0-9]|2[0-8])\z");

    private string? TaskText(string key,IClickableMenu? menu,bool item)
    {
        // These menus send the same labels through both normal text and hover text.
        switch(MenuSection.VisiblePage(menu)){
            case CarpenterMenu:
                return Field(key,"UI","Carpenter_Upgrade")??Field(key,"UI","Carpenter_SelectBuilding_Upgrade")
                    ??Index("Buildings").GetValueOrDefault(key);
            case BuildingPaintMenu:return Index("Buildings").GetValueOrDefault(key);
            case BuildingSkinMenu:return Field(key,"Buildings","BuildingSkinMenu_ChooseAppearance");
            case DialogueBox {isQuestion:true}:
                return Field(key,"UI","Carpenter_DemolishCabinConfirm")??Field(key,"Locations","ScienceHouse_Carpenter_UpgradeHouse2");
            case AnimalPage:return Index("FarmAnimals").GetValueOrDefault(key);
            case AnimalQueryMenu animal:return AnimalText(key,animal);
            case PurchaseAnimalsMenu:return AnimalText(key,null);
        }
        if(item)return null;
        switch(menu){
            case QuestLog:return JournalText(key)??OrderItemText(key);
            case SpecialOrdersBoard:return OrderItemText(key);
            case ShippingMenu:
                if(DateLine.IsMatch(key))return InventoryLine(key);
                // ShippingMenu draws name + unit price + dot leaders together. The total is separate.
                var price=ShippingPrice.Match(key);
                if(!price.Success)return null;
                string name=price.Groups[1].Value;
                string? product=ItemLabel(name);
                string money=Pair("Strings/StringsFromCSFiles").Chinese["LoadGameMenu.cs.11020"];
                return product==null?null:product+" × "+string.Format(money,price.Groups[2].Value);
            case ProfileMenu:
                var date=BirthdayDate.Match(key);
                if(date.Success&&Index("StringsFromCSFiles").GetValueOrDefault(date.Groups[1].Value) is string season)
                    return string.Format(Pair("Strings/UI").Chinese["BirthdayOrder"],date.Groups[2].Value,season);
                // ProfileMenu removes the parentheses used on SocialPage and capitalizes the label.
                string label="("+key.ToLowerInvariant()+")";
                return (Index("StringsFromCSFiles").GetValueOrDefault(label)??Index("UI").GetValueOrDefault(label))
                    ?.Trim('(',')','（','）');
            default:return null;
        }
    }

    // Read only the fields already materialized by QuestLog.draw. Quest getters can regenerate tasks.
    private string? JournalText(string key)
    {
        if(Game1.player?.questLog is not { } quests)return null;
        foreach(var q in quests){
            if(q==null)continue;
            if(q._questDescription is string body&&Key(body)==key)return QuestTranslation.Resolve(q);
            if(q._questTitle is string title&&Key(title)==key)return JournalTitle(key,q);
            if(q._currentObjective is not string current||Key(current)!=key)continue;
            var objective=q switch{
                ItemDeliveryQuest it=>it.objective.Value,
                ResourceCollectionQuest gather=>gather.objective.Value,
                FishingQuest fish=>fish.objective.Value,
                SlayMonsterQuest hunt=>hunt.objective.Value,
                SocializeQuest social=>social.objective.Value,
                _=>null
            };
            if(objective==null)continue;
            const string id="ObjectiveReturnToNPC",returnToNpc=@"Strings\Quests:"+id;
            if(objective.translationKey is string reference&&reference.Length==returnToNpc.Length&&
                OfficialText.HasPrefix(reference,returnToNpc)){
                var pair=Pair("Strings/Quests");
                return Unwrap(key,pair.English[id],out var npc)&&Index("NPCNames").GetValueOrDefault(npc) is string who
                    ?string.Format(pair.Chinese[id],who):null;
            }
            if(QuestTranslation.Expand(objective,false,0) is string en&&Key(en)==key)
                return QuestTranslation.Expand(objective,true,0);
        }
        return null;
    }

    private string? JournalTitle(string key,Quest quest)
    {
        string? id=quest switch{
            ItemDeliveryQuest=>"ItemDeliveryQuestTitle",FishingQuest=>"FishingQuestTitle",
            ResourceCollectionQuest=>"ResourceQuestTitle",SlayMonsterQuest=>"MonsterQuestTitle",_=>null
        };
        if(id==null)return null;
        var titles=Pair("Strings/1_6_Strings");
        if(!Unwrap(key,titles.English[id],out var name))return null;
        string? target;
        if(quest is SlayMonsterQuest hunt){
            var monsters=Pair("Data/Monsters");
            string monster=hunt.monsterName.Value;
            if(monster==null||!monsters.English.TryGetValue(monster,out var en)||en[(en.LastIndexOf('/')+1)..]!=name||
                !monsters.Chinese.TryGetValue(monster,out var zh))return null;
            target=zh[(zh.LastIndexOf('/')+1)..];
        }else target=Index(quest is ItemDeliveryQuest?"NPCNames":"Objects").GetValueOrDefault(name);
        return string.IsNullOrEmpty(target)?null:string.Format(titles.Chinese[id],target);
    }

    private string? Field(string key,string table,string id)
    {
        var pair=Pair("Strings/"+table);
        if(!pair.English.TryGetValue(id,out var en)||!pair.Chinese.TryGetValue(id,out var zh))return null;
        return Translation.Fill(en,zh,key,id,Parameter);

        string? Parameter(string field,int slot,string value)=>field switch{
            "Carpenter_DemolishCabinConfirm"=>value,
            "ScienceHouse_Carpenter_UpgradeHouse2"=>(slot==0?CoinAmount(value):WholeNumber(value))?value:null,
            "AnimalQuery_Moving_CantLiveThere" or "PurchaseAnimalsMenu.cs.11326"=>Index("FarmAnimals").GetValueOrDefault(value),
            _=>Index(slot==0?"Buildings":"FarmAnimals").GetValueOrDefault(value)
        };
    }

    private string? AnimalText(string key,AnimalQueryMenu? menu)
    {
        if(Index("FarmAnimals").GetValueOrDefault(key) is string type)return type;
        if(menu==null){
            const string code="StringsFromCSFiles";
            // FarmAnimal combines two localized sentences, then wraps them to the card.
            var text=Pair("Strings/"+code);
            string? Description(string id){
                if(!text.English.TryGetValue(id,out var home)||!key.EndsWith(" "+home,StringComparison.Ordinal))return null;
                string? first=Index(code).GetValueOrDefault(key[..^(home.Length+1)]);
                return first!=null&&text.Chinese.TryGetValue(id,out var second)?first+"\n"+second:null;
            }
            return Field(key,code,"PurchaseAnimalsMenu.cs.11355")??Field(key,code,"PurchaseAnimalsMenu.cs.11326")
                ??Description("PurchaseAnimalsMenu.cs.11335")??Description("PurchaseAnimalsMenu.cs.11344");
        }
        var ui=Pair("Strings/UI");
        const string parent="AnimalQuery_Parent",sell="AnimalQuery_Sell",choose="AnimalQuery_ChooseBuilding";
        if(Unwrap(key,ui.English[parent],out var name))return string.Format(ui.Chinese[parent],name);
        if(Unwrap(key,ui.English[sell],out var amount)&&uint.TryParse(amount,System.Globalization.NumberStyles.None,null,out _))
            return string.Format(ui.Chinese[sell],amount);
        if((Field(key,"UI",choose)??Field(key,"UI","AnimalQuery_Moving_CantLiveThere")) is string move)return move;
        // Calling FarmAnimal.getMoodMessage again can change the animal's state.
        var moods=Pair("Strings/FarmAnimals");
        foreach(var (id,en) in moods.English)
            if(id.StartsWith("MoodMessage_",StringComparison.Ordinal)&&Unwrap(key,en,out var pet)&&
                (menu.animal==null||Key(menu.animal.displayName)==pet)&&moods.Chinese.TryGetValue(id,out var zh))
                return string.Format(zh,pet);
        return null;
    }

    // PondQueryMenu keeps its request private. Extract one phrase between the
    // template's literals, then require the entire message to round-trip.
    private string? PondRequest(string key)
    {
        var ui=Pair("Strings/UI");
        foreach(var (id,en) in ui.English){
            bool pending=id.StartsWith("PondQuery_StatusRequestPending",StringComparison.Ordinal);
            if(!pending&&!id.StartsWith("PondQuery_StatusRequestComplete",StringComparison.Ordinal))continue;
            string slot=pending?"{1} {0}":"{0}";
            int at=en.IndexOf(slot,StringComparison.Ordinal);
            if(at<0||!ui.Chinese.TryGetValue(id,out var zh))continue;
            // A demanding fish can repeat the item on either side of the quantity.
            int start=en.LastIndexOf('}',at)+1,end=en.IndexOf('{',at+slot.Length);
            var before=en.AsSpan(start,at-start);
            var after=en.AsSpan()[(at+slot.Length)..(end<0?en.Length:end)];
            int left=key.AsSpan().IndexOf(before);
            if(left<0||start==0&&left!=0)continue;
            var rest=key.AsSpan()[(left+before.Length)..];
            int right=rest.IndexOf(after);
            if(right<=0)continue;
            string phrase=rest[..right].ToString();
            int space=pending?phrase.IndexOf(' '):-1;
            if(pending&&space<=0)continue;
            string amount=pending?phrase[..space].ToLowerInvariant():"";
            string shown=phrase[(space+1)..];
            var names=Ingredients(Pair("Strings/Objects"));
            string? name=shown;
            if(pending&&amount is not ("a" or "an")){
                if(!WholeNumber(amount)||amount is "0" or "1")continue;
                name=SingularItem(names,shown);
            }else if(pending&&GameLexicon.getProperArticleForWord(shown)!=amount)continue;
            if(name==null||names.GetValueOrDefault(name) is not string item||
                GameLexicon.capitalize(string.Format(en,shown,amount,name))!=key)continue;
            string count=amount is "a" or "an"?ui.Chinese["PondQuery_StatusRequestOneCount"]:amount;
            return string.Format(zh,item,count,item);
        }
        return null;
    }

    private string? SingularItem(Dictionary<string,string?> names,string shown)
    {
        if(!tables.TryGetValue("#itemPlurals",out var plural)){
            plural=new(StringComparer.Ordinal);
            foreach(string singular in names.Keys){
                string form=GameLexicon.makePlural(singular,false);
                if(!plural.TryAdd(form,singular))plural[form]=null;
            }
            tables["#itemPlurals"]=plural;
        }
        return plural.GetValueOrDefault(shown);
    }
}
