using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// The game's localized loader shares a language-dependent global asset map.
// Read each installed file pair in isolation, without changing that map.
internal sealed class OfficialText
{
    internal readonly Dictionary<string,string> English,Chinese;

    // Inline resource keys use either separator regardless of the host OS.
    // Compare the prefix in place, without rewriting the item ID or allocating in draw hooks.
    internal static bool HasPrefix(string text,string prefix,StringComparison comparison=StringComparison.Ordinal)
    {
        if(text.Length<prefix.Length)return false;
        int separator=prefix.IndexOf('\\');
        return separator>=0&&text[separator] is '\\' or '/'&&
            text.AsSpan(0,separator).Equals(prefix.AsSpan(0,separator),comparison)&&
            text.AsSpan(separator+1).StartsWith(prefix.AsSpan(separator+1),comparison);
    }

    internal OfficialText(string file)
    {
        using var loader=new ContentManager(Game1.content.ServiceProvider,Game1.content.RootDirectory);
        Chinese=loader.Load<Dictionary<string,string>>(file+".zh-CN");
        English=loader.Load<Dictionary<string,string>>(file);
    }
}

internal sealed class Translation
{
    private string? asset, lastKey, lastLine, lastResult;
    private OfficialText? source;
    private readonly Func<string,int,string,string?>? parameter;
    private static readonly char[] Breaks={'#','|'};
    private static readonly char[] Unsupported={'$','#','|','[',']','{','}','^','¦','@','%'};
    private static readonly string[] Variables={"%year","%season","%time","%adj","%noun"};

    internal Translation(){}
    internal Translation(Func<string,int,string,string?> parameter)=>this.parameter=parameter;

    internal void Clear()
    {
        asset=lastKey=lastLine=lastResult=null;
        source=null;
    }

    // A single semantic line can wrap across several physical pages.
    internal static string? CurrentLine(Dialogue? dialogue)=>
        dialogue?.dialogues!=null && (uint)dialogue.currentDialogueIndex<(uint)dialogue.dialogues.Count
            ?dialogue.dialogues[dialogue.currentDialogueIndex]?.Text:null;

    // The prompt and its answers share one resource, bounded to the current speaker.
    internal OfficialText? Source(string file)
    {
        if(file!=asset){
            asset=file;
            source=null;
            source=new OfficialText(file);
        }
        return source;
    }

    internal string? Resolve(DialogueBox box)
    {
        var d=box.characterDialogue;
        if(d?.TranslationKey is not string key)return null;
        string? line=CurrentLine(d);
        if(string.IsNullOrWhiteSpace(line))return null;
        if(ReferenceEquals(key,lastKey)&&ReferenceEquals(line,lastLine))return lastResult;
        lastKey=key;lastLine=line;lastResult=null;
        try{
            int colon=key.IndexOf(':');
            if(colon<1||colon==key.Length-1)return null;
            string file=key[..colon].Replace('\\','/');
            if(!Supported(file))return null;
            var pair=Source(file);
            string id=key[(colon+1)..];
            if(pair==null||!pair.English.TryGetValue(id,out var en)||
                !pair.Chinese.TryGetValue(id,out var zh))return null;
            return lastResult=(en.Contains("$y '",StringComparison.Ordinal)
                ?MenuTranslation.QuickText(en,zh,MenuTranslation.Key(line),box):null)
                ??Match(en,zh,line,d,parameter);
        }
        // Missing assets or unexpected dialogue formats must not disable lookup.
        catch(Exception){return null;}
    }

    private static bool Supported(string file)=>
        !file.Contains("..",StringComparison.Ordinal)&&
        (file.Equals("Data/ExtraDialogue",StringComparison.OrdinalIgnoreCase)||
         file.Equals("Data/EngagementDialogue",StringComparison.OrdinalIgnoreCase)||
         file.StartsWith("Characters/Dialogue/",StringComparison.OrdinalIgnoreCase)||
         file.StartsWith("Strings/",StringComparison.OrdinalIgnoreCase));

    // Match only text already selected by the game. Never re-create a Dialogue,
    // evaluate a condition, advance the RNG or execute an item/action command.
    internal static string? Match(string en,string zh,string current,Dialogue d,Func<string,int,string,string?>? parameter=null)
    {
        var source=en.Split(Breaks);
        var target=zh.Split(Breaks);
        if(source.Length!=target.Length)return null;
        current=MenuTranslation.Key(current.Trim().TrimEnd('{'));
        string? found=null;
        for(int i=0;i<source.Length;i++){
            if(source[i].Length==0||source[i][0]=='$'&&!source[i].StartsWith("${",StringComparison.Ordinal))continue;
            if(i>0&&source[i-1].StartsWith("$r ",StringComparison.Ordinal))continue;
            string? translated;
            if(parameter!=null&&source[i].Contains('%')&&Array.Exists(Variables,source[i].Contains)){
                translated=FillVariables(source[i],target[i],current,d,parameter);
                if(translated==null)continue;
            }
            else{
                string pattern=MenuTranslation.Key(Clean(source[i],d));
                if(pattern==current)translated=Clean(target[i],d);
                else{
                    if(parameter==null||!pattern.Contains('{')||d.TranslationKey is not string key)continue;
                    translated=Fill(pattern,Clean(target[i],d),current,key.Replace('\\','/'),parameter);
                    if(translated==null)continue;
                }
            }
            if(translated.Length==0||translated.IndexOfAny(Unsupported)>=0||translated==current)return null;
            if(found!=null&&translated!=found)return null;
            found=translated;
        }
        return found;

    }

    // Time and random nouns are already visible. Never sample the clock or
    // reroll a dialogue to reconstruct what the player was shown.
    private static string? FillVariables(string pattern,string target,string line,Dialogue d,Func<string,int,string,string?> parameter)
    {
        if(pattern.Contains('{')||target.Contains('{'))return null;
        for(int i=0;i<Variables.Length;i++){
            string token=Variables[i];
            if(!pattern.Contains(token,StringComparison.Ordinal))continue;
            string slot="{"+i+"}";
            pattern=pattern.Replace(token,slot);
            target=target.Replace(token,slot);
        }
        return Fill(MenuTranslation.Key(Clean(pattern,d)),Clean(target,d),line,"",(_,slot,value)=>parameter(Variables[slot],slot,value));
    }

    // FromTranslation keeps the key but discards its arguments. Recover only
    // values bounded by exact literal text in the selected dialogue segment.
    internal static string? Fill(string pattern,string target,string line,string key,Func<string,int,string,string?> parameter)
    {
        int slot=pattern.IndexOf('{');
        if(slot<0||pattern.Length==3||!line.AsSpan().StartsWith(pattern.AsSpan(0,slot)))return null;
        Span<(int Start,int Length)> seen=stackalloc (int,int)[10];
        seen.Clear();
        int start=slot;
        while(slot>=0){
            if(slot+2>=pattern.Length||pattern[slot+1] is < '0' or > '9'||pattern[slot+2]!='}')return null;
            int next=pattern.IndexOf('{',slot+3);
            var separator=pattern.AsSpan(slot+3,(next<0?pattern.Length:next)-slot-3);
            var remaining=line.AsSpan(start);
            if(next>=0&&separator.IsEmpty||next<0&&!remaining.EndsWith(separator))return null;
            int length=next<0?remaining.Length-separator.Length:remaining.IndexOf(separator);
            if(length<=0||remaining[..length].IndexOfAny(Unsupported)>=0)return null;
            int index=pattern[slot+1]-'0';
            var previous=seen[index];
            if(previous.Length>0){
                if(!remaining[..length].SequenceEqual(line.AsSpan(previous.Start,previous.Length)))return null;
            }
            else{
                seen[index]=(start,length);
                string? value=parameter(key,index,line.Substring(start,length));
                if(value==null||value.Contains('{')||value.Contains('}'))return null;
                target=target.Replace(pattern.Substring(slot,3),value);
            }
            start+=length+separator.Length;
            slot=next;
        }
        return string.IsNullOrWhiteSpace(target)||target.Contains('{')||target.Contains('}')?null:target;
    }

    private static string Clean(string text,Dialogue d)
    {
        if(text.Contains('^')||text.Contains('¦'))text=d.applyGenderSwitch(text,false);
        if(text.Contains('$')||text.Contains('['))
            text=Regex.Replace(text,@"\$(?:[hslauk]|\d+)|\[\d[\d ]*\]","");
        if(text.Contains('%')){
            text=text.Replace("%noturn","").Replace("%fork","");
            if(text.Contains("%revealtaste:",StringComparison.Ordinal))
                text=Regex.Replace(text,@"%revealtaste:[A-Za-z0-9_]+:[0-9]+\z","");
            // A leading % also marks narration. Keep unknown %tokens unresolved.
            if(text.Length>1&&text[0]=='%'&&text[1] is not (>= 'a' and <= 'z'))text=text[1..];
        }
        if((text.Contains('@')||text.Contains('%'))&&Game1.player!=null)text=d.ReplacePlayerEnteredStrings(text);
        return text.Trim();
    }
}
