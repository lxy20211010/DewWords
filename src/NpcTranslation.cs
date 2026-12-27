using System;
using System.Collections.Generic;
using System.Globalization;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    // Resolve slots by their original resource and meaning, never by guessing
    // from arbitrary words on screen. Names entered by players stay unchanged.
    private string? DialogueParameter(string key,int slot,string value)
    {
        const string extra="Data/ExtraDialogue:",code="Strings/StringsFromCSFiles:";
        bool working=key.StartsWith(extra+"Farm_RobinWorking",StringComparison.Ordinal);
        if(working&&slot==1)return WholeNumber(value)?value:null;
        if(working||key.StartsWith(extra+"Robin_",StringComparison.Ordinal))
            return Index("Buildings").GetValueOrDefault(value);
        if(key.StartsWith(extra+"PurchasedItem_",StringComparison.Ordinal)){
            if(slot==0){
                if(value==Game1.player?.Name)return value;
                var words=Pair("Strings/Lexicon");
                const string farmer="GenericPlayerTerm";
                return words.English.GetValueOrDefault(farmer)==value?words.Chinese.GetValueOrDefault(farmer):null;
            }
            if(slot==1||slot==3&&key==extra+"PurchasedItem_5_Cooking")return value is "a" or "an"?"":null;
            if(slot==2){
                // The article slot can be "a fresh". Its second word precedes the item.
                var codeText=Pair("Strings/StringsFromCSFiles");
                if(codeText.English.TryGetValue("SeedShop.cs.9701",out var article)&&article.StartsWith("a ",StringComparison.Ordinal)){
                    string prefix=article[2..]+" ";
                    if(value.StartsWith(prefix,StringComparison.Ordinal))value=value[prefix.Length..];
                }
                return ItemLabel(value);
            }
            if(slot==3&&key.StartsWith(extra+"PurchasedItem_3_",StringComparison.Ordinal))return WholeNumber(value)?value:null;
            return DescriptionWord(value);
        }
        switch(key){
            case "%adj":case "%noun":
                // TranslateArraysOfStrings uses these consecutive resource IDs.
                var strings=Pair("Strings/StringsFromCSFiles");
                int first=key=="%adj"?679:699,last=key=="%adj"?698:721;
                for(int i=first;i<=last;i++){
                    string id="Dialogue.cs."+i;
                    if(string.Equals(strings.English.GetValueOrDefault(id),value,StringComparison.OrdinalIgnoreCase))
                        return strings.Chinese.GetValueOrDefault(id);
                }
                return null;
            case "%season":
                return value is "Spring" or "Summer" or "Fall" or "Winter"?Index("StringsFromCSFiles").GetValueOrDefault(value):null;
            case "%time":
                if(!DateTime.TryParseExact(value,"h:mm tt",CultureInfo.InvariantCulture,DateTimeStyles.None,out var time))return null;
                var clock=Pair("Strings/StringsFromCSFiles");
                return clock.Chinese.TryGetValue(time.Hour<12?"DayTimeMoneyBox.cs.10370":"DayTimeMoneyBox.cs.10371",out var period)
                    ?period+time.ToString("h:mm",CultureInfo.InvariantCulture):null;
            case extra+"NewChild_Adoption":case extra+"NewChild_FirstChild":
            case code+"PurchaseAnimalsMenu.cs.11311":case code+"PurchaseAnimalsMenu.cs.11314":
            case "Strings/1_6_Strings:AdoptedPet_Marnie":return value;
            case extra+"Clint_StillWorking":return Index("Tools").GetValueOrDefault(value);
            case code+"NPC.cs.3985":case code+"Event.cs.1736":case code+"Event.cs.1738":
                return Index("NPCNames").GetValueOrDefault(value);
            case code+"Event.cs.1801" when slot==1:return value is "a" or "an"?"":null;
            case code+"Event.cs.1801":case code+"ItemRecovery_Engaged":
            case "Strings/Characters:Phone_Gus_Open":case "Strings/Characters:Phone_Gus_Open_Rare":
            case "Strings/Characters:Phone_Gus_Closed":return ItemLabel(value);
            case code+"ItemRecovery_Engaged_Stack":
                var names=Ingredients(Pair("Strings/Objects"));
                return SingularItem(names,value) is string item?names.GetValueOrDefault(item):null;
            default:return WholeNumber(value)?value:null;
        }
    }

    // NPCs randomly choose from aligned lists. Read the already selected word
    // instead of asking the game to roll it again.
    private string? DescriptionWord(string word)
    {
        const string table="#descriptionWords";
        if(!tables.TryGetValue(table,out var words)){
            words=new(StringComparer.Ordinal);
            var pair=Pair("Strings/Lexicon");
            foreach(var (id,en) in pair.English){
                if(!id.StartsWith("Random",StringComparison.Ordinal)||!pair.Chinese.TryGetValue(id,out var zh))continue;
                string[] a=en.Split('#'),b=zh.Split('#');
                if(a.Length!=b.Length)continue;
                for(int i=0;i<a.Length;i++)Add(words,a[i],b[i]);
            }
            tables[table]=words;
        }
        return words.GetValueOrDefault(word);
    }

    // Ignore non-matches. Identical translations agree, conflicting ones are ambiguous.
    private static bool TryMergeMatch(ref string? result,string? candidate)
    {
        if(candidate==null)return true;
        if(result!=null)return result==candidate;
        result=candidate;
        return true;
    }

    private string? NpcText(string key,DialogueBox box)
    {
        var d=box.characterDialogue;
        if(d==null)return null;
        if(box.isQuestion)return d.TranslationKey is string source?QuestionText(box,source,key):null;

        // NPC.GetGiftReaction creates its generic dialogue without a resource key.
        // Use only this speaker's reaction columns, never the item-ID columns.
        if(d.TranslationKey!=null||d.speaker?.name?.Value is not string who||
            who.StartsWith("Universal_",StringComparison.Ordinal)||
            Translation.CurrentLine(d) is not string line||Key(line)!=key)return null;
        var pair=Pair("Data/NPCGiftTastes");
        if(!pair.English.TryGetValue(who,out var en)||!pair.Chinese.TryGetValue(who,out var zh))return null;
        string[] a=en.Split('/'),b=zh.Split('/');
        if(a.Length<9||b.Length<9)return null;
        string? result=null;
        for(int i=0;i<=8;i+=2)
            if(!TryMergeMatch(ref result,Translation.Match(a[i],b[i],key,d)))return null;
        if(result!=null||!ValidAssetName(who)||Game1.game1?.instanceGameLocation?.currentEvent!=null)return result;

        // chooseResponse discards the key. Only search the current speaker's
        // quick replies, and only for the exact line now on screen.
        var lines=who=="Lewis"?Pair("Strings/Characters"):Dialogue.Source("Characters/Dialogue/"+who);
        if(lines==null)return null;
        foreach(var (id,script) in lines.English){
            if(who=="Lewis"&&id!="Phone_Ring_Lewis"||!script.Contains("$y '",StringComparison.Ordinal)||
                !lines.Chinese.TryGetValue(id,out var translated))continue;
            if(!TryMergeMatch(ref result,QuickText(script,translated,key,box)))return null;
        }
        return result;
    }

    private string? QuestionText(DialogueBox box,string source,string key)
    {
        int colon=source.IndexOf(':');
        if(colon<1)return null;
        string file=source[..colon].Replace('\\','/'),id=source[(colon+1)..];
        const string prefix="Characters/Dialogue/";
        if(file is not ("Data/ExtraDialogue" or "Strings/StringsFromCSFiles" or "Strings/Characters")&&
            (!file.StartsWith(prefix,StringComparison.Ordinal)||!ValidAssetName(file[prefix.Length..])))return null;
        var pair=Dialogue.Source(file);
        if(pair==null||!pair.English.TryGetValue(id,out var en)||!pair.Chinese.TryGetValue(id,out var zh))return null;
        return ChoiceText(en,zh,key,box);
    }

    private string? ChoiceText(string en,string zh,string key,DialogueBox box)
    {
        if(en.Contains("$y '",StringComparison.Ordinal))return QuickText(en,zh,key,box);
        if(!box.isQuestion||box.responses==null||!en.Contains("$r ",StringComparison.Ordinal))return null;
        string? responseKey=null;
        foreach(var response in box.responses){
            if(response?.responseText is not string text||Key(text)!=key)continue;
            responseKey=response.responseKey;
            break;
        }
        if(string.IsNullOrWhiteSpace(responseKey))return null;
        string[] a=en.Split('#','|'),b=zh.Split('#','|');
        if(a.Length!=b.Length)return null;
        string? result=null;
        for(int i=1;i<a.Length;i++){
            // A $r directive identifies the response. Never evaluate the command.
            if(!a[i-1].StartsWith("$r ",StringComparison.Ordinal)||Key(a[i-1])!=Key(b[i-1]))continue;
            string[] args=a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
            // Some event options have extra effects after the response key.
            if(args.Length<4||args[3]!=responseKey)continue;
            var match=Translation.Match(a[i],b[i],key,box.characterDialogue,DialogueParameter);
            if(!TryMergeMatch(ref result,match))return null;
        }
        return result;
    }

    // $y holds one prompt followed by alternating options and NPC replies.
    // Never treat an unselected reply as part of the question or option page.
    internal static string? QuickText(string en,string zh,string key,DialogueBox box)
    {
        static string[]? Fields(string script)
        {
            int start=script.IndexOf("$y '",StringComparison.Ordinal);
            if(start<0||start>0&&script[start-1]!='#')return null;
            start+=4;
            // A reply can contain its own #$b# page break.
            int end=script.IndexOf("'#",start,StringComparison.Ordinal);
            if(end<0&&script.EndsWith('\''))end=script.Length-1;
            return end>start?script[start..end].Split('_'):null;
        }
        var d=box.characterDialogue;
        if(Translation.CurrentLine(d) is not string line||Fields(en) is not { } a||Fields(zh) is not { } b||
            a.Length!=b.Length||a.Length<5||a.Length%2==0)return null;
        bool current=Key(line.TrimEnd('{'))==key.TrimEnd('{');
        string? prompt=Translation.Match(a[0],b[0],line,d);
        if(prompt!=null&&current)return prompt;

        // One vanilla event splits the last response at an emote. The game
        // moves its sentence to the prompt and consumes a dot as the quote.
        const string breakEn="**...#$b#",breakZh="**……";
        int split=a[^1].IndexOf(breakEn,StringComparison.Ordinal);
        int cut=b[^1].IndexOf(breakZh,StringComparison.Ordinal);
        if(split>1&&cut>1&&a[^1].StartsWith("**",StringComparison.Ordinal)&&b[^1].StartsWith("**",StringComparison.Ordinal)){
            cut+=breakZh.Length;
            if(current&&box.isQuestion)
                return Translation.Match(a[^1][(split+breakEn.Length)..],b[^1][cut..],line.TrimEnd('\''),d);
            a[^1]=a[^1][..(split+"**..".Length)];
            b[^1]=b[^1][..cut];
        }
        if(box.isQuestion){
            // Some questions have a second visible line before the choices.
            if(prompt==null&&(d.currentDialogueIndex<1||
                Translation.Match(a[0],b[0],d.dialogues[d.currentDialogueIndex-1].Text,d)==null))return null;
            if(box.responses==null||box.responses.Length!=a.Length/2)return null;
            string? answer=null;
            for(int i=1;i<a.Length;i+=2){
                var response=box.responses[i/2];
                if(response?.responseKey!="quickResponse"+i||
                    Translation.Match(a[i],b[i],response.responseText,d) is not string choice)return null;
                if(Key(response.responseText)==key)answer=choice;
            }
            return answer;
        }
        if(!current||d.TranslationKey!=null)return null;
        static string Pages(string text)=>text.Replace("**","\u0001").Replace('*','#').Replace('\u0001','*');
        string? result=null;
        for(int i=2;i<a.Length;i+=2)
            if(!TryMergeMatch(ref result,Translation.Match(Pages(a[i]),Pages(b[i]),line,d)))return null;
        return result;
    }
}
