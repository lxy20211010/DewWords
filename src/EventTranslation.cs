using System;
using System.Collections.Generic;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    // Bound memory to the last event asset and one script. Never retain game objects.
    private (string File,OfficialText Text)? eventSource;
    private (string Id,string[] Live,string[] English,string[] Chinese)? eventScript;

    private void ClearEventText()
    {
        eventSource=null;eventScript=null;
    }

    private OfficialText EventSource(string file)
    {
        if(eventSource is { } saved&&saved.File==file)return saved.Text;
        ClearEventText();
        var pair=new OfficialText(file);
        eventSource=(file,pair);
        return pair;
    }

    private string? EventText(string key,DialogueBox box)
    {
        var location=Game1.game1?.instanceGameLocation;
        var scene=location?.currentEvent;
        var dialogue=box.characterDialogue;
        if(scene is {isFestival:true,id:string id}&&id.StartsWith("festival_",StringComparison.Ordinal)&&dialogue!=null){
            string date=id["festival_".Length..];
            if(!ValidAssetName(date))return null;
            string file="Data/Festivals/"+date;
            if(dialogue.TranslationKey is not string reference)
                return ActorText(EventSource(file),box,key,null);
            reference=reference.Replace('\\','/');
            if(!reference.StartsWith(file+":",StringComparison.Ordinal))return null;
            string field=reference[(file.Length+1)..];
            var pair=EventSource(file);
            return pair.English.TryGetValue(field,out var en)&&pair.Chinese.TryGetValue(field,out var zh)
                ?ChoiceText(en,zh,key,box)??Translation.Match(en,zh,key,dialogue):null;
        }
        if(!string.IsNullOrEmpty(dialogue?.TranslationKey))return null;
        bool screening=scene?.id=="MovieTheaterScreening";
        if(screening||scene==null&&location is MovieTheater){
            if(dialogue?.speaker!=null)return ActorText(Pair("Strings/MovieReactions"),box,key,screening);
            return screening?Index("Movies").GetValueOrDefault(key):null;
        }
        if(scene?.fromAssetName==null||string.IsNullOrEmpty(scene.id))return null;
        const string prefix="Data/Events/";
        string asset=scene.fromAssetName.Replace('\\','/');
        if(!asset.StartsWith(prefix,StringComparison.Ordinal)||!ValidAssetName(asset[prefix.Length..]))return null;
        return ScriptText(EventSource(asset),scene,box,key);
    }

    private static bool ValidAssetName(string leaf)=>
        leaf.Length>0&&!leaf.Contains('/')&&!leaf.Contains('\\')&&!leaf.Contains(':')&&!leaf.Contains('.');

    private string? ActorText(OfficialText pair,DialogueBox box,string key,bool? screening)
    {
        var dialogue=box.characterDialogue;
        string? who=dialogue.speaker?.Name;
        if(string.IsNullOrEmpty(who))return null;
        string prefix=who+"_";
        string? found=null;
        foreach(var (field,en) in pair.English){
            if(field!=who&&!field.StartsWith(prefix,StringComparison.Ordinal))continue;
            if(screening.HasValue&&screening!=field.EndsWith("_DuringMovie",StringComparison.Ordinal))continue;
            // Avoid expanding player-dependent tokens in unrelated lines.
            if(!pair.Chinese.TryGetValue(field,out var zh))continue;
            string? result=ChoiceText(en,zh,key,box);
            if(result==null&&Key(en).Contains(key,StringComparison.Ordinal))result=Translation.Match(en,zh,key,dialogue);
            if(result==null)continue;
            if(found!=null&&found!=result)return null;
            found=result;
        }
        return found;
    }

    // Read only the command the game selected. Never run an event precondition,
    // token parser, dialogue constructor or random branch to infer the answer.
    private void SelectScript(OfficialText pair,Event scene)
    {
        eventScript=null;
        static string[] Commands(string script)=>ArgUtility.SplitQuoteAware(script,'/',
            StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries,true);
        // Some events reuse an ID for two different preconditions. Accept a
        // unique exact script first, otherwise only one possible command count.
        string prefix=scene.id+"/";
        (string Field,string[] Commands)? candidate=null,exact=null;
        int count=0;
        foreach(var (field,script) in pair.English){
            if(field!=scene.id&&!field.StartsWith(prefix,StringComparison.Ordinal))continue;
            var lines=Commands(script);
            if(lines.Length!=scene.eventCommands.Length)continue;
            candidate=(field,lines);
            count++;
            if(!lines.AsSpan().SequenceEqual(scene.eventCommands))continue;
            if(exact.HasValue)return;
            exact=candidate;
        }
        if(count!=1)candidate=exact;
        if(candidate is not { } selected||!pair.Chinese.TryGetValue(selected.Field,out var zh))return;
        var translated=Commands(zh);
        if(selected.Commands.Length!=translated.Length)return;
        // Reject reordered or inserted commands even if both scripts have the same length.
        static ReadOnlySpan<char> Verb(string command){
            int space=command.IndexOf(' ');
            return space<0?command.AsSpan():command.AsSpan(0,space);
        }
        for(int i=0;i<translated.Length;i++)
            if(!Verb(selected.Commands[i]).SequenceEqual(Verb(translated[i])))return;
        eventScript=(scene.id,scene.eventCommands,selected.Commands,translated);
    }

    private string? ScriptText(OfficialText pair,Event scene,DialogueBox box,string key)
    {
        var dialogue=box.characterDialogue;
        int index=scene.CurrentCommand;
        if(scene.eventCommands==null||(uint)index>=(uint)scene.eventCommands.Length)return null;
        if(eventScript?.Id!=scene.id||eventScript?.Live!=scene.eventCommands)SelectScript(pair,scene);
        if(eventScript is not { } script||scene.eventCommands[index]!=script.English[index])return null;
        var source=ArgUtility.SplitBySpaceQuoteAware(script.English[index]);
        var target=ArgUtility.SplitBySpaceQuoteAware(script.Chinese[index]);
        if(source.Length<2||source.Length!=target.Length||source[0]!=target[0])return null;
        if(source[0].Equals("message",StringComparison.OrdinalIgnoreCase)){
            string translated=target[1].Trim();
            return dialogue?.speaker==null&&Key(source[1])==key&&translated.Length>0&&translated!=key&&
                translated.IndexOfAny(Control)<0&&!translated.Contains('%')?translated:null;
        }
        if(source.Length<3||source[1]!=target[1]||dialogue?.speaker?.Name!=source[1].TrimEnd('?'))return null;
        if(source[0].Equals("speak",StringComparison.OrdinalIgnoreCase))
            return ChoiceText(source[2],target[2],key,box)??Translation.Match(source[2],target[2],key,dialogue);
        if(!source[0].Equals("splitSpeak",StringComparison.OrdinalIgnoreCase))return null;
        var choices=source[2].Split('~');var answers=target[2].Split('~');
        if(choices.Length!=answers.Length)return null;
        string? match=null;
        for(int i=0;i<choices.Length;i++){
            if(!Key(choices[i]).Contains(key,StringComparison.Ordinal)||
                Translation.Match(choices[i],answers[i],key,dialogue) is not string result)continue;
            if(match!=null&&match!=result)return null;
            match=result;
        }
        return match;
    }
}
