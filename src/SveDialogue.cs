using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using StardewValley.Menus;

namespace DewWords;

// SVE uses vanilla dialogue boxes. Materialize only paired, visible fragments
// on the loader thread. Never instantiate a Dialogue or evaluate a game command.
internal sealed class SveDialogue
{
    internal const string Id="FlashShifter.StardewValleyExpandedCP";
    private static readonly string[] Variables={"@","%farm","%pet","%kid1","%kid2","%time","%year"};
    private static readonly Regex Emote=new(@"\$(?:[hslauk]|\d+)(?![A-Za-z0-9])");
    private static readonly Regex Gift=new(@"\[(?:[0-9][0-9 ]*|FlashShifter\.StardewValleyExpandedCP_[A-Za-z0-9_]+)\]");
    private static readonly Regex UnknownVariable=new(@"%(?!(?:farm|pet|kid1|kid2|time|year)(?![a-zA-Z0-9_]))");
    private static readonly char[] Unsafe={'$','#','|','[',']','¦','<','>','\\'};
    private readonly Dictionary<(string Text,string? Scope),string?> exact=new();
    private readonly Dictionary<(char First,char Last),List<Template>?> templates=new();
    private sealed record Template(string En,string Zh,string? Scope);
    private (string En,string Zh)? quick;
    private readonly Dictionary<string,string> continued=new(StringComparer.OrdinalIgnoreCase);
    private int remaining=40_000;

    // The bundled study notes are tied to the exact English revision. Prefer
    // the player's translations, even for a partial language pack.
    internal static void Supplement(IEnumerable<string> rows,Dictionary<string,string> en,Dictionary<string,string> zh)
    {
        foreach(string row in rows){
            var fields=row.Split('\t');
            if(fields.Length!=3||fields[1].Length!=64||!en.TryGetValue(fields[0],out var source)||
               source.Length>4096||zh.TryGetValue(fields[0],out var local)&&ModTextIndex.HasHan(local))continue;
            string digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
            if(digest.Equals(fields[1],StringComparison.OrdinalIgnoreCase))zh[fields[0]]=fields[2];
        }
    }

    // Some events store the $r marker at the end of one translation key and
    // the answer at the start of the next. File iteration order is irrelevant.
    internal void LinkChoices(IReadOnlyDictionary<string,string> en,IReadOnlyDictionary<string,string> zh)
    {
        foreach(var (key,value) in en){
            if(!value.EndsWith('#')||value.Length>4096||key.Length>256||!zh.TryGetValue(key,out string? target))continue;
            int pos=value.LastIndexOf("#$r ",StringComparison.Ordinal);
            int dot=key.LastIndexOf('.');
            if(pos<0||dot<1||key.Length-dot>7||!target.EndsWith(value[pos..],StringComparison.Ordinal))continue;
            string number=key[(dot+1)..];
            if(!int.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out int n))continue;
            string[] args=value[(pos+1)..^1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(args.Length!=4||args[3].Contains('#'))continue;
            string next=key[..(dot+1)]+(n+1).ToString("D"+number.Length,CultureInfo.InvariantCulture);
            if(en.ContainsKey(next)&&zh.ContainsKey(next))continued[next]=args[3];
        }
    }

    internal bool IsChoice(string key)=>continued.ContainsKey(key);

    internal void Add(string key,string source,string target)
    {
        if(remaining<0||key.Length>256||source.Length==0||target.Length==0||
           !ModTextIndex.HasHan(target)||ModTextIndex.HasHan(source)||key.StartsWith("Mail.",StringComparison.OrdinalIgnoreCase))return;
        int dot=key.IndexOf('.');
        string actor=dot>0?key[..dot]:"";
        if(key=="Linus.Event2.05"&&source.StartsWith("$y '",StringComparison.Ordinal)&&target.StartsWith("$y '",StringComparison.Ordinal)){
            quick=(source,target);
            return;
        }
        // Two known malformed separators and an empty page in 1.15.11.
        // Only exact displayed text can match after normalizing the separators.
        source=Breaks(source);target=Breaks(target);
        string[] a=source.Split('#','|'),b=target.Split('#','|');
        if(a.Length!=b.Length||a.Length>128)return;
        // Equal segment counts alone do not guarantee that choices and branches
        // still correspond. Check all delimiters and instructions before indexing.
        int left=0,right=0;
        for(int i=0;i<a.Length;i++){
            left+=a[i].Length;right+=b[i].Length;
            if(i+1<a.Length&&source[left++]!=target[right++])return;
            a[i]=a[i].Trim();b[i]=b[i].Trim();
            if(a[i].StartsWith('$')||b[i].StartsWith('$')){
                if(MenuTranslation.Key(a[i])!=MenuTranslation.Key(b[i]))return;
                if(a[i] is not ("$b" or "$e")&&!a[i].StartsWith("$q ",StringComparison.Ordinal)&&
                    !a[i].StartsWith("$r ",StringComparison.Ordinal)&&!a[i].StartsWith("$p ",StringComparison.Ordinal)&&
                    !a[i].StartsWith("$query ",StringComparison.Ordinal))return;
            }
        }
        for(int i=0;i<a.Length;i++){
            if(a[i].StartsWith('$'))continue;
            string? response=i==0?continued.GetValueOrDefault(key):null;
            if(i>0&&a[i-1].StartsWith("$r ",StringComparison.Ordinal)){
                var args=a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(args.Length<4)continue;
                response=args[3];
            }
            if(HasVariants(actor,a[i],b[i])){
                var leftText=a[i].Split('^');var rightText=b[i].Split('^');
                for(int j=0;j<2;j++)AddLine(leftText[j],rightText[j],actor,response);
                continue;
            }
            AddLine(a[i],b[i],actor,response);
            // Event questions sometimes have no NPC. A short prompt can still
            // be identified by the first answer ID present on the screen.
            if(i>0&&i+1<a.Length&&!Shared(a[i])&&a[i-1].StartsWith("$q ",StringComparison.Ordinal)&&
               a[i+1].StartsWith("$r ",StringComparison.Ordinal)){
                var args=a[i+1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(args.Length>=4)AddLine(a[i],b[i],"?"+args[3],null);
            }
        }
    }

    private static bool Shared(string en)=>en=="{1} Farm"||en.Length>=20&&ModTextIndex.CountWords(en)>=4;
    private static string Breaks(string s)=>s.Replace("#$b$","#$b#").Replace("#$b##$b#","#$b#");

    // A caret can be a line break on a sign. Only pair two non-empty dialogue
    // variants. The game selects one; never infer gender from the save.
    private static bool HasVariants(string actor,string en,string zh)
    {
        static bool Two(string text){
            int at=text.IndexOf('^');
            return at>0&&at<text.Length-1&&text.LastIndexOf('^')==at;
        }
        return actor is not ("String" or "DarkShrine")&&Two(en)&&Two(zh);
    }

    private static string Clean(string text)
    {
        if(text.Contains('$'))text=Emote.Replace(text,"");
        text=text.Replace("%noturn","").Replace("%fork","").Replace("{{FarmName}}","%farm");
        if(text.Length>1&&text[0]=='%'&&text[1] is not (>= 'a' and <= 'z'))text=text[1..];
        return MenuTranslation.Key(text);
    }

    private void AddLine(string en,string zh,string actor,string? response)
    {
        if(en.Contains('[')||zh.Contains('[')){
            // Item commands have already run in the game. Strip only identical
            // lists of recognized IDs. Never create an item or reroll a gift.
            var a=Gift.Matches(en);var b=Gift.Matches(zh);
            if(a.Count!=b.Count)return;
            for(int i=0;i<a.Count;i++)
                if(!a[i].ValueSpan[1..^1].Trim().SequenceEqual(b[i].ValueSpan[1..^1].Trim()))return;
            en=Gift.Replace(en,"");zh=Gift.Replace(zh,"");
        }
        en=Clean(en);zh=Clean(zh);
        if(en.Length==0||!ModTextIndex.HasHan(zh)||en.IndexOfAny(Unsafe)>=0||zh.IndexOfAny(Unsafe)>=0||
           en.Contains('{')||en.Contains('}')||zh.Contains('{')||zh.Contains('}')||en.Contains('^')||zh.Contains('^'))return;
        if(en.Contains('%')&&UnknownVariable.IsMatch(en)||zh.Contains('%')&&UnknownVariable.IsMatch(zh))return;
        bool dynamic=false;
        for(int i=0;i<Variables.Length;i++){
            string token=Variables[i];
            bool used=en.Contains(token,StringComparison.Ordinal);
            if(used!=zh.Contains(token,StringComparison.Ordinal))return;
            if(!used)continue;
            dynamic=true;
            string slot="{"+i+"}";
            en=en.Replace(token,slot);zh=zh.Replace(token,slot);
        }
        if(en.Contains('%')||zh.Contains('%'))return;
        // Short greetings are only meaningful with a matching actor. Choices
        // have their own stable response key, including when the speaker changes.
        string? scope=response!=null?"#"+response:Shared(en)?null:actor;
        if(scope==""||--remaining<0)return;
        if(!dynamic){
            if(!exact.TryAdd((en,scope),zh)&&exact[(en,scope)]!=zh)exact[(en,scope)]=null;
            return;
        }
        if(en.Length<=3)return;
        // A null character denotes an edge occupied by a variable. Group by
        // both ends so a leading player name never entails a full table scan.
        var bucket=(en[0]=='{'?'\0':en[0],en[^1]=='}'?'\0':en[^1]);
        if(!templates.TryGetValue(bucket,out var list))templates[bucket]=list=new();
        if(list==null)return;
        if(list.Count>=256){templates[bucket]=null;return;}
        list.Add(new(en,zh,scope));
    }

    internal string? Resolve(string source,DialogueBox box,Func<string,int,string,string?> parameter,ModTextIndex? index=null)
    {
        if(remaining<0)return index?.Find(source);
        if(source.Length is 0 or >4096)return null;
        string shown=MenuTranslation.Key(source.Replace('^',' ')).TrimEnd('{');
        if(shown.Length==0)return null;
        string? response=null;
        if(box.isQuestion&&box.responses!=null){
            foreach(var option in box.responses){
                if(option?.responseText is not string text||MenuTranslation.Key(text)!=shown)continue;
                if(string.IsNullOrEmpty(option.responseKey)||response!=null&&response!=option.responseKey)return null;
                response=option.responseKey;
            }
        }
        var d=box.characterDialogue;
        string? actor=d?.speaker?.name?.Value;
        if(actor==null&&response==null&&box.isQuestion&&box.responses is {Length:>0}&&
           box.responses[0]?.responseKey is string first)actor="?"+first;
        if(actor=="Linus"&&quick is { } script&&MenuTranslation.QuickText(script.En,script.Zh,shown,box) is string answer)
            return answer;
        if(response==null&&Translation.CurrentLine(d) is string line){
            string full=MenuTranslation.Key(line).TrimEnd('{');
            if(full.Length>4096||full!=shown&&
               !full.StartsWith(shown+" ",StringComparison.Ordinal)&&!full.EndsWith(" "+shown,StringComparison.Ordinal)&&
               !full.Contains(" "+shown+" ",StringComparison.Ordinal))return null;
            shown=full;
        }
        // A prior conflict in the shared table vetoes an otherwise plausible
        // match. Likewise a conflicting dialogue must not fall back to shared.
        string? common=null;
        if(index!=null){
            common=index.Find(shown,null,out bool conflict);
            if(conflict)return null;
        }
        return Find(shown,actor,response,parameter,common);
    }

    internal string? Find(string shown,string? actor,string? response,Func<string,int,string,string?> parameter,string? result=null)
    {
        if(remaining<0||shown.Length is 0 or >4096)return null;
        string? scope=response==null?actor:"#"+response;
        if(scope!=null&&exact.TryGetValue((shown,scope),out var local)){
            if(local==null||result!=null&&result!=local)return null;
            result=local;
        }
        if(response==null&&exact.TryGetValue((shown,null),out var common)){
            if(common==null||result!=null&&result!=common)return null;
            result=common;
        }
        for(int i=0;i<4;i++){
            var bucket=((i&1)==0?shown[0]:'\0',(i&2)==0?shown[^1]:'\0');
            if(!templates.TryGetValue(bucket,out var candidates))continue;
            if(candidates==null)return null;
            foreach(var rule in candidates){
                if(rule.Scope!=null?rule.Scope!=scope:response!=null)continue;
                string? match=Translation.Fill(rule.En,rule.Zh,shown,"",parameter);
                if(match==null)continue;
                if(result!=null&&result!=match)return null;
                result=match;
            }
        }
        return result;
    }

    internal static string Variable(int slot)=>Variables[slot];
}
