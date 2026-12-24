using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    // drawObjectDialogue and createQuestionDialogue discard the translation key.
    // Only try known system prompts whose visible arguments we can validate.
    private static readonly (string File,string[] Fields)[] Prompts={
        ("Strings/Locations",new[]{
            "BusStop_BuyTicketToDesert","BuyTicket","Mines_Fallen","Mines_FallenFar","Club_QiCoins",
            "ScienceHouse_Carpenter_NotEnoughWood","ScienceHouse_Carpenter_NotEnoughHardwood",
            "LockedDoor_OpenRange","LockedDoor_FriendsOnly","DoorUnlock_NotFriend_Male",
            "DoorUnlock_NotFriend_Female","DoorUnlock_NotFriend_Couple"
        }),
        ("Strings/StringsFromCSFiles",new[]{
            "Game1.cs.3159","Game1.cs.3160","Object.cs.12929","Farmer.cs.1919","Farmer.cs.1922",
            "Event.cs.1740","Event.cs.1741","Event.cs.1857","NPC.cs.3981","NPC.cs.3987"
        }),
        ("Strings/Buildings",new[]{"PiecesOfHay","AddedHay"}),
        ("Strings/1_6_Strings",new[]{"MasteryCave","GoldenParrot_Yes","Waiver_Note","FoundABook"})
    };

    private string? PromptText(string key,DialogueBox box,string source)
    {
        if(box.characterDialogue!=null)return null;
        Func<string,int,string,string?> parameter=PromptParameter;
        if(!box.isQuestion&&key.Contains("--------------",StringComparison.Ordinal))
            return ComputerReport(source,parameter);
        foreach(var (file,fields) in Prompts){
            var pair=Pair(file);
            foreach(string id in fields)
                if(pair.English.TryGetValue(id,out var en)&&pair.Chinese.TryGetValue(id,out var zh)&&
                    Translation.Fill(en,zh,key,id,parameter) is string result)return result;
        }
        return null;
    }

    // Object.ShowFarmComputerReport sends one message with optional rows.
    // Read the displayed snapshot in order, never recompute farm statistics.
    private string? ComputerReport(string source,Func<string,int,string,string?> parameter)
    {
        var rows=source.Trim().TrimEnd('^').Split(new[]{'^','\n'},StringSplitOptions.TrimEntries);
        if(rows.Length is <8 or >11||rows[1]!="--------------")return null;
        var pair=Pair("Strings/StringsFromCSFiles");
        int row=0;
        bool Read(string field,bool optional=false){
            string id="FarmComputer_"+field;
            if(row==rows.Length||Translation.Fill(pair.English[id],pair.Chinese[id],rows[row],id,parameter) is not string zh)
                return optional;
            rows[row++]=zh;
            return true;
        }
        bool farm=Read("Intro_Farm");
        if(!farm&&!Read("Intro_NamedLocation")){
            const string generic="FarmComputer_Intro_Generic";
            if(rows[0]!=pair.English[generic])return null;
            rows[0]=pair.Chinese[generic];
        }
        row=2;
        if(!Read("PiecesHay",!farm)||!Read("TotalCrops")||!Read("CropsReadyForHarvest")||
            !Read("CropsUnwatered")||!Read("CropsReadyForHarvest_Greenhouse",true)||!Read("TotalOpenHoeDirt")||
            !Read("TotalForage",farm)||!Read("MachinesReady")||farm&&!Read("FarmCave")||row!=rows.Length)return null;
        return string.Join('\n',rows);
    }

    private static bool CoinAmount(string value)=>WholeNumber(value)||
        Regex.IsMatch(value,@"\A[1-9][0-9]{0,2}(?:,[0-9]{3})+\z");

    private string? PromptParameter(string id,int slot,string value)
    {
        switch(id){
            case "FarmComputer_Intro_Farm":return Game1.player?.farmName?.Value==value?value:null;
            case "FarmComputer_Intro_NamedLocation":
                return Index("StringsFromCSFiles").GetValueOrDefault(value)??Index("WorldMap").GetValueOrDefault(value)
                    ??Index("Locations").GetValueOrDefault(value);
            case "FarmComputer_FarmCave":
                var words=Pair("Strings/Lexicon");
                const string yes="QuestionDialogue_Yes",no="QuestionDialogue_No";
                return value==words.English[yes]?words.Chinese[yes]:value==words.English[no]?words.Chinese[no]:null;
            case "GoldenParrot_Yes":return CoinAmount(value)?value:null;
            case "LockedDoor_OpenRange":
                // Some doors strip spaces from Game1.getTimeOfDayString.
                if(value.Length is 6 or 7&&!value.Contains(' '))value=value.Insert(value.Length-2," ");
                return DialogueParameter("%time",slot,value);
            case "LockedDoor_FriendsOnly":case "DoorUnlock_NotFriend_Male":
            case "DoorUnlock_NotFriend_Female":case "DoorUnlock_NotFriend_Couple":
            case "Event.cs.1740":case "Event.cs.1741":case "NPC.cs.3981":case "NPC.cs.3987" when slot==0:
                return Index("NPCNames").GetValueOrDefault(value);
            case "Farmer.cs.1919" when slot==1:return value is "a" or "an"?"":null;
            case "Farmer.cs.1919":case "Farmer.cs.1922" when slot==1:
            case "Game1.cs.3159":case "Game1.cs.3160":case "Event.cs.1857":case "FoundABook":
                return ItemLabel(value);
            default:return WholeNumber(value)?value:null;
        }
    }
}
