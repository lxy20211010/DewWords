using System;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    private string? NpcText(string key,DialogueBox box)
    {
        var d=box.characterDialogue;
        if(d==null)return null;
        if(box.isQuestion){
            if(d.TranslationKey is not string source||box.responses==null)return null;
            foreach(var answer in box.responses)
                if(answer?.responseText is string text&&Key(text)==key)
                    return AnswerText(d,source,answer.responseKey,key);
            return null;
        }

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
        for(int i=0;i<=8;i+=2){
            var match=Translation.Match(a[i],b[i],key,d);
            if(match==null)continue;
            if(result!=null&&result!=match)return null;
            result=match;
        }
        return result;
    }

    private string? AnswerText(Dialogue d,string source,string responseKey,string key)
    {
        int colon=source.IndexOf(':');
        if(colon<1||string.IsNullOrWhiteSpace(responseKey))return null;
        string file=source[..colon].Replace('\\','/'),id=source[(colon+1)..];
        const string prefix="Characters/Dialogue/";
        if(file!="Data/ExtraDialogue"&&(!file.StartsWith(prefix,StringComparison.Ordinal)||file.Contains("..",StringComparison.Ordinal)||
            file.IndexOf('/',prefix.Length)>=0))return null;
        var pair=Dialogue.Source(file);
        if(pair==null||!pair.English.TryGetValue(id,out var en)||!pair.Chinese.TryGetValue(id,out var zh))return null;
        string[] a=en.Split('#','|'),b=zh.Split('#','|');
        if(a.Length!=b.Length)return null;
        string? result=null;
        for(int i=1;i<a.Length;i++){
            // A $r directive identifies the response. Never evaluate the command.
            if(!a[i-1].StartsWith("$r ",StringComparison.Ordinal)||Key(a[i-1])!=Key(b[i-1]))continue;
            string[] args=a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(args.Length!=4||args[3]!=responseKey)continue;
            var match=Translation.Match(a[i],b[i],key,d);
            if(match==null)continue;
            if(result!=null&&result!=match)return null;
            result=match;
        }
        return result;
    }
}
