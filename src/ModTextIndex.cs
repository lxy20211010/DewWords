using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace DewWords;

// Build once from complete language pairs. Do not keep the original i18n dictionaries
// or run a mod's dialogue, scripts or substitutions to recreate a visible string.
internal sealed class ModTextIndex
{
    private const int MaxLength=4096;
    private const string LookupId="Pathoschild.LookupAnything";
    private LookupTemplates? lookup;
    private SveDialogue? sve;
    private HashSet<(string Name,string Description)>? sveItems;
    internal SveDialogue? Sve=>shared!=null?sve:null;
    private const string Slot="\u0001";
    private static readonly char[] Commands={'#','$','@','¦','^','|','[',']','<','>','\\'};
    private static readonly Regex Numeric=new(@"\{0\}|\{\{ *(count|amount|number|quantity|value|level|days|price|total|percent|max|min) *\}\}",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private readonly Dictionary<string,Dictionary<string,string?>> mods=new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string,string?>? shared=new(StringComparer.Ordinal);
    private int entriesLeft=50_000,charsLeft=4*1024*1024;
    internal bool HasEntries=>mods.Count!=0;

    internal void Add(string id,IReadOnlyDictionary<string,string> english,IReadOnlyDictionary<string,string> chinese,
                      CancellationToken token=default,IReadOnlyDictionary<string,string>? speakers=null)
    {
        if(entriesLeft<0||charsLeft<0||string.IsNullOrWhiteSpace(id)||id.Length>256||english.Count==0||chinese.Count==0)return;
        // Only a complete source can prove that a translation is unique.
        // Keep earlier, fully loaded mod-specific tables if the budget runs out.
        entriesLeft-=english.Count;
        if(entriesLeft<0){mods.Remove(id);shared=null;return;}
        if(!mods.TryGetValue(id,out var local))mods[id]=local=new(StringComparer.Ordinal);
        bool isLookup=LookupId.Equals(id,StringComparison.OrdinalIgnoreCase);
        bool isSve=SveDialogue.Id.Equals(id,StringComparison.OrdinalIgnoreCase);
        if(isSve)(sve??=new()).LinkChoices(english,chinese);
        int processed=0;
        foreach(var (key,source) in english){
            if((processed++&255)==0)token.ThrowIfCancellationRequested();
            if(!chinese.TryGetValue(key,out var target)||source.Length>MaxLength||target.Length>MaxLength)continue;
            if(isSve&&target.Contains('\u200b'))target=target.Replace("\u200b","");
            charsLeft-=source.Length+target.Length;
            if(charsLeft<0){mods.Remove(id);shared=null;return;}
            if(isSve){
                if(key.StartsWith("Mail.",StringComparison.OrdinalIgnoreCase)){
                    sve!.AddMail(key,source,target,english,chinese);
                    continue;
                }
                sve!.Add(key,source,target,speakers?.GetValueOrDefault(key));
                if(sve.IsChoice(key))continue;
                if(key.EndsWith(".name",StringComparison.Ordinal)&&
                   (key.StartsWith("object.",StringComparison.Ordinal)||key.StartsWith("weapon.",StringComparison.Ordinal)||
                    key.StartsWith("big-craftables.",StringComparison.Ordinal)||key.StartsWith("boots.",StringComparison.Ordinal))&&
                   english.TryGetValue(key[..^4]+"description",out var description)&&Plain(source)&&Plain(description))
                    (sveItems??=new()).Add((MenuTranslation.Key(source),MenuTranslation.Key(description)));
            }
            if(isLookup){
                if(source.Contains('{'))(lookup??=new()).Add(key,source,target);
                if((key,source,target) is ("item.recipes-for-machine.same-as-input","[same as input]","[与输入物品相同]") or
                   ("npc.can-romance.married","You're married! <","你们已结婚！♡")){
                    Insert(local,source,target);
                    continue;
                }
            }
            if(!Plain(source)||!Plain(target))continue;
            string en=MenuTranslation.Key(source),zh=MenuTranslation.Key(target);
            if(!HasHan(zh)||HasHan(en))continue;
            if(en.Contains('{')){
                var slot=Numeric.Match(en);
                if(!slot.Success||!zh.Contains(slot.Value,StringComparison.Ordinal))continue;
                en=en.Remove(slot.Index,slot.Length).Insert(slot.Index,Slot);
                zh=zh.Replace(slot.Value,Slot);
                if(zh.IndexOf(Slot,StringComparison.Ordinal)!=zh.LastIndexOf(Slot,StringComparison.Ordinal)||Digit(en)>=0)continue;
            }
            if(en.Contains('{')||en.Contains('}')||zh.Contains('{')||zh.Contains('}'))continue;
            int words=CountWords(en);
            if(words==0)continue;
            Insert(local,en,zh);
            if(shared!=null&&words>=4&&en.Length>=20)Insert(shared,en,zh);
        }
    }

    internal void DisableShared()=>shared=null;

    // A short label in a vanilla menu has no mod owner. Require both pieces
    // of one SVE item in the very same visible tooltip before allowing it.
    internal int ItemDescription(ReadOnlySpan<MenuField> fields)
    {
        if(Sve==null||sveItems==null||fields.Length<2||!fields[0].Section.IsTip)return -1;
        string name=MenuTranslation.Key(fields[0].Text);
        for(int i=1;i<fields.Length&&fields[i].Section==fields[0].Section;i++){
            string body=MenuTranslation.Key(fields[i].Text);
            if(sveItems.Contains((name,body)))return i;
        }
        return -1;
    }

    internal void Complete()
    {
        if(shared==null)sve=null;
        else sve?.Compact();
    }

    private static void Insert(Dictionary<string,string?> table,string en,string zh)
    {
        if(!table.TryAdd(en,zh)&&table[en]!=zh)table[en]=null;
    }

    private static bool Plain(string text)
    {
        if(text is not {Length:>0 and <=MaxLength}||text.IndexOfAny(Commands)>=0)return false;
        for(int i=0;i<text.Length;i++){
            char c=text[i];
            if(char.IsControl(c)&&!char.IsWhiteSpace(c))return false;
            if(c=='%'&&(i==0||text[i-1]!='}'&&!char.IsDigit(text[i-1])||i+1<text.Length&&IsLetter(text[i+1])))return false;
        }
        return true;
    }

    internal static bool HasHan(string s)
    {
        foreach(char c in s)if(c is >= '\u3400' and <= '\u9fff')return true;
        return false;
    }

    private static bool IsLetter(char c)=>c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

    // Avoid applying a mod-specific meaning to a short vanilla label when the
    // source mod is unknown. Even long sentences must agree across all mods.
    internal static int CountWords(string s)
    {
        int words=0;
        bool inWord=false;
        foreach(char c in s){
            if(c==' '){inWord=false;continue;}
            if(inWord||!IsLetter(c))continue;
            inWord=true;
            if(++words==4)break;
        }
        return words;
    }

    private static int Digit(string s)
    {
        for(int i=0;i<s.Length;i++)if(s[i] is >= '0' and <= '9')return i;
        return -1;
    }

    internal string? Find(string english,string? modId=null)=>Find(english,modId,out _);

    internal string? Find(string english,string? modId,out bool conflict)
    {
        conflict=false;
        var table=modId==null?shared:mods.GetValueOrDefault(modId);
        if(table==null||english is not {Length:>0 and <=MaxLength}||english.Contains(Slot,StringComparison.Ordinal))return null;
        string key=MenuTranslation.Key(english.Replace('^',' '));
        bool literal=table.TryGetValue(key,out var value);
        bool isLookup=LookupId.Equals(modId,StringComparison.OrdinalIgnoreCase);
        if(literal&&value==null){
            conflict=true;
            // The menu doesn't tell us which field owns a repeated label.
            return !isLookup?null:key switch {
                "Love"=>"好感度","Growth"=>"生长情况","Sells for"=>"售价",
                "Drops"=>"掉落物，鱼塘产物","Health"=>"生命值，耐久度",_=>null
            };
        }
        int start=Digit(key);
        int end=start+1;
        if(start>=0)while(end<key.Length&&key[end] is >= '0' and <= '9')end++;
        if(start<0||end-start>10||!table.TryGetValue(string.Concat(key.AsSpan(0,start),Slot,key.AsSpan(end)),out var pattern))
            return !literal&&isLookup?lookup?.Find(key):value;
        if(pattern==null){conflict=true;return null;}
        string translated=pattern.Replace(Slot,key[start..end]);
        conflict=literal&&translated!=value;
        return conflict?null:translated;
    }
}
