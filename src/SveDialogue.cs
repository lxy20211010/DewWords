using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// SVE uses vanilla dialogue boxes. Materialize only paired, visible fragments
// on the loader thread. Never instantiate a Dialogue or evaluate a game command.
internal sealed class SveDialogue
{
    internal const string Id="FlashShifter.StardewValleyExpandedCP";
    internal const string MachineNote="（机翻）";
    private const int MaxLines=40_000,MaxPages=96,MaxCandidates=64;
    private static readonly string[] Variables={"@","%farm","%pet","%kid1","%kid2","%time","%year","%secretsanta"};
    private static readonly Regex Emote=new(@"\$(?:[hslauk]|\d+)(?![A-Za-z0-9])");
    private static readonly Regex Gift=new(@"\[(?:[0-9][0-9 ]*|FlashShifter\.StardewValleyExpandedCP_[A-Za-z0-9_]+)\]");
    private static readonly Regex UnknownVariable=new(@"(?<![0-9])%(?!(?:farm|pet|kid1|kid2|time|year|secretsanta)(?![a-zA-Z0-9_]))|(?<=[0-9])%[a-zA-Z0-9_]");
    private static readonly Regex PrefixEmote=new(@"^\$[0-9]{1,2}(?=[A-Za-z])");
    private static readonly Regex MailAction=new(@"^\$action AddMail Current [\w.]+$");
    private const string MailScope="\0letter";
    private static readonly Regex Stationery=new(@"(?:\[(?:letterbg [\w./ -]+|textcolor \w+)\])+\z");
    private static readonly char[] Unsafe={'$','#','|','[',']','¦','<','>','\\'};
    private readonly Dictionary<(string Text,string? Scope),string?> lines=new();
    private Dictionary<(string Text,string? Scope),Cue> cues=new();
    private sealed record Cue(string Actor,string[]? Script,int Part,string Zh,Cue? Next);
    private readonly Dictionary<(char First,char Last),List<Template>?> templates=new();
    private sealed record Template(string En,string Zh,string? Scope);
    internal const string PurchaseKey=@"Data\ExtraDialogue:PurchasedItem_Teen";
    private (string En,string Zh)? quick,purchase;
    private readonly Dictionary<string,string> continued=new(StringComparer.OrdinalIgnoreCase);
    private int remaining=MaxLines;

    // The bundled study notes are tied to the exact English revision. Prefer
    // the player's translations, even for a partial language pack.
    internal static void Supplement(IEnumerable<string> rows,Dictionary<string,string> en,Dictionary<string,string> zh,
                                    Dictionary<string,string>? speakers=null,CancellationToken token=default)
    {
        int count=0;
        foreach(string row in rows){
            if((count++&255)==0)token.ThrowIfCancellationRequested();
            if(row.Length>8500)continue;
            var fields=row.Split('\t');
            if(fields.Length is not (3 or 4)||fields[1].Length!=64||!en.TryGetValue(fields[0],out var source)||source.Length>4096)continue;
            bool translate=fields[2].Length>0&&(!zh.TryGetValue(fields[0],out var local)||!ModTextIndex.HasHan(local));
            bool bind=fields.Length==4&&speakers!=null&&fields[3].Length is >0 and <=64;
            if(!translate&&!bind)continue;
            if(fields[2].Length>4096)continue;
            string digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
            if(!digest.Equals(fields[1],StringComparison.OrdinalIgnoreCase))continue;
            if(translate)zh[fields[0]]=fields[2];
            if(bind)speakers![fields[0]]=fields[3];
        }
    }

    // Some events store the $r marker at the end of one translation key and
    // the answer at the start of the next. File iteration order is irrelevant.
    internal void LinkChoices(IReadOnlyDictionary<string,string> en,IReadOnlyDictionary<string,string> zh)
    {
        int capacity=Math.Min(Math.Min(en.Count,zh.Count),MaxLines);
        lines.EnsureCapacity(capacity);
        cues.EnsureCapacity(capacity);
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

    // Drop build-time references to scripts as soon as the pack is complete.
    internal void Compact()
    {
        var ambiguous=new Dictionary<(string,string?),Cue>();
        foreach(var (key,value) in lines)
            if(value==null&&cues.TryGetValue(key,out var cue))ambiguous.Add(key,cue);
        cues=ambiguous;
    }

    internal static string Speaker(string key)
    {
        const string festival="DesertFestival_";
        int dot=key.IndexOf('.');
        string actor=key.StartsWith(festival,StringComparison.Ordinal)?key[festival.Length..].Split('_')[0]:dot>0?key[..dot]:"";
        return actor switch {
            "victor"=>"Victor",
            "WizardDialogue" or "Magnus"=>"Wizard",
            "Marlon"=>"MarlonFay",
            "Morris"=>"MorrisTod",
            "Gunther"=>"GuntherSilvian",
            "FakeScarlett"=>"ScarlettFake",
            "Henchman"=>"SVE_Henchman",
            _=>actor
        };
    }

    internal void Add(string key,string source,string target,string? speaker=null)
    {
        if(remaining<0||key.Length>256||source.Length==0||target.Length==0||
           !ModTextIndex.HasHan(target)||ModTextIndex.HasHan(source))return;
        string actor=speaker??Speaker(key);
        if(IsSign(key,source)){
            AddSign(source,target);
            return;
        }
        if(key=="Linus.Event2.05"&&source.StartsWith("$y '",StringComparison.Ordinal)&&target.StartsWith("$y '",StringComparison.Ordinal)){
            quick=(source,target);
            return;
        }
        // The roommate water-bowl greeting uses a format slot for the pet.
        // Never interpret arbitrary numbered i18n slots as a name.
        if(key.Contains(".FixedRoommateDialogue.",StringComparison.Ordinal)&&source.Contains("{0}'s water bowl")&&target.Contains("{0}")){
            source=source.Replace("{0}","%pet");target=target.Replace("{0}","%pet");
        }
        source=Breaks(source);target=Breaks(target);
        string[] a=source.Split('#','|'),b=target.Split('#','|');
        if(!Align(source,target,a,b,out bool linear))return;
        linear&=!IsChoice(key);
        // A gender variant replaces one page. Keep each complete sequence
        // intact instead of inserting both alternatives into one conversation.
        if(linear&&source.Contains('^')){
            if(AddVariants(a,b,actor))return;
            linear=false;
        }
        for(int i=0;i<a.Length;i++){
            if(a[i].StartsWith('$'))continue;
            string? response=i==0?continued.GetValueOrDefault(key):null;
            if(i>0&&a[i-1].StartsWith("$r ",StringComparison.Ordinal)){
                var args=a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(args.Length<4)continue;
                response=args[3];
            }
            if(HasVariants(a[i],b[i])){
                var leftText=a[i].Split('^');var rightText=b[i].Split('^');
                for(int j=0;j<2;j++)AddLine(leftText[j],rightText[j],actor,response);
                continue;
            }
            // The same question can occur in several events. Match it to
            // the first response ID on screen, even if no speaker is present.
            if(i>0&&i+1<a.Length&&a[i-1].StartsWith("$q ",StringComparison.Ordinal)&&
               a[i+1].StartsWith("$r ",StringComparison.Ordinal)){
                var args=a[i+1].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(args.Length>=4)AddLine(a[i],b[i],actor,"?"+args[3]);
                continue;
            }
            AddLine(a[i],b[i],actor,response,linear?a:null,i);
        }
    }

    // Equal segment counts alone do not guarantee that choices and branches
    // still correspond. Check all delimiters and instructions before indexing.
    private static bool Align(string source,string target,string[] a,string[] b,out bool linear)
    {
        linear=a.Length%2==1&&!source.Contains('|')&&!source.Contains("$k");
        if(a.Length!=b.Length||a.Length>2*MaxPages)return false;
        int left=0,right=0;
        for(int i=0;i<a.Length;i++){
            left+=a[i].Length;right+=b[i].Length;
            if(i+1<a.Length&&source[left++]!=target[right++])return false;
            a[i]=a[i].Trim();b[i]=b[i].Trim();
            if(i>0&&i+1<a.Length&&((a[i],b[i]) is ("e","$e") or ("$e","e")))a[i]=b[i]="$e";
            if(a[i].StartsWith('$'))a[i]=PrefixEmote.Replace(a[i],"");
            linear&=i%2==1?a[i] is "$b" or "$e":a[i].Length>0&&!a[i].StartsWith('$');
            if(!a[i].StartsWith('$')&&!b[i].StartsWith('$'))continue;
            if(MenuTranslation.Key(a[i])!=MenuTranslation.Key(b[i])||!Instruction(a[i]))return false;
        }
        return true;
    }

    private static bool Instruction(string s)=>s is "$b" or "$e"||s.StartsWith("$q ",StringComparison.Ordinal)||
        s.StartsWith("$r ",StringComparison.Ordinal)||s.StartsWith("$p ",StringComparison.Ordinal)||
        s.StartsWith("$query ",StringComparison.Ordinal)||MailAction.IsMatch(s)||
        s.Length is 2 or 3&&int.TryParse(s.AsSpan(1),NumberStyles.None,CultureInfo.InvariantCulture,out _);

    private static bool Shared(string en)=>en=="{1} Farm"||en.Length>=20&&ModTextIndex.CountWords(en)>=4;
    private static string Breaks(string s)=>s.Replace("#$b$","#$b#").Replace("#$b##$b#","#$b#");

    internal static bool IsSign(string key,string text)
    {
        // Some event directions live under an NPC's key. A blank line with
        // an explicit direction is not a male/female dialogue separator.
        if(text.StartsWith('@')&&text.Contains("^^>",StringComparison.Ordinal))return true;
        return (key.StartsWith("String.",StringComparison.Ordinal)||key.StartsWith("DarkShrine.",StringComparison.Ordinal)||
                key.StartsWith("Townhouse.String.",StringComparison.Ordinal))&&
               (text.Contains('^')||text.StartsWith("> ",StringComparison.Ordinal));
    }

    // Sign prefixes are map symbols, including @. Never substitute the player's
    // name or match a single destination out of a multi-line sign.
    private void AddSign(string source,string target)
    {
        static char Direction(string line)=>line.Length>0&&line[0] is '@' or '>' or '=' or '`'?line[0]:'\0';
        static bool Valid(string line)=>line.Length==0||
            line.AsSpan(Direction(line)=='\0'?0:1).IndexOfAny("#@|$%[]<>\\{}¦")<0;
        const string farm="{{FarmName}}";
        var a=source.Split('^');var b=target.Split('^');
        if(a.Length!=b.Length||a.Length>32)return;
        bool dynamic=source.Contains(farm);
        for(int i=0;i<a.Length;i++){
            string en=a[i].Replace(farm,"").Trim(),zh=b[i].Replace(farm,"").Trim();
            // A fixed multi-line plaque can quote code. Allow only these spaced
            // operators in the source body, and still index the whole sign verbatim.
            if(!dynamic&&i>1&&a[1].Length==0&&Direction(en)=='\0')
                en=en.Replace(" || "," ").Replace(" > "," ");
            if(Direction(en)!=Direction(zh)||(en.Length==0)!=(zh.Length==0)||!Valid(en)||!Valid(zh)||
               a[i].Contains(farm)!=b[i].Contains(farm))return;
        }
        string shown=MenuTranslation.Key(source.Replace('^',' ').Replace(farm,"{1}"));
        if(shown.Length<(a.Length==1?8:12)||--remaining<0)return;
        Insert(shown,target.Replace('^','\n').Replace(farm,"{1}").Trim(),null,"",null,0,dynamic);
    }

    // The game selects one variant. Never infer gender from the save.
    private bool AddVariants(string[] a,string[] b,string actor)
    {
        var other=(string[])a.Clone();
        var translated=(string[])b.Clone();
        for(int i=0;i<a.Length;i+=2)
            if((a[i].Contains('^')||b[i].Contains('^'))&&!HasVariants(a[i],b[i]))return false;
        for(int i=0;i<a.Length;i+=2){
            if(!a[i].Contains('^'))continue;
            int x=a[i].IndexOf('^'),y=b[i].IndexOf('^');
            other[i]=a[i][(x+1)..];translated[i]=b[i][(y+1)..];
            a[i]=a[i][..x];b[i]=b[i][..y];
        }
        for(int i=0;i<a.Length;i+=2){
            AddLine(a[i],b[i],actor,null,a,i);
            AddLine(other[i],translated[i],actor,null,other,i);
        }
        return true;
    }

    private static bool HasVariants(string en,string zh)
    {
        static bool Two(string text){
            int at=text.IndexOf('^');
            return at>0&&at<text.Length-1&&text.LastIndexOf('^')==at;
        }
        return Two(en)&&Two(zh);
    }

    private static string Clean(string text)
    {
        if(text.Contains('$'))text=Emote.Replace(text,"");
        text=text.Replace("%noturn","").Replace("%fork","").Replace("{{FarmName}}","%farm");
        if(text.Length>1&&text[0]=='%'&&text[1] is not (>= 'a' and <= 'z'))text=text[1..];
        return MenuTranslation.Key(text);
    }

    private void AddLine(string en,string zh,string actor,string? response,string[]? script=null,int part=0)
    {
        // A dangling '$' after a gift can remain on screen after the game
        // removes the item ID. Keep both spellings only for that verified gift.
        bool giftSuffix=false;
        if(en.EndsWith('$')&&zh.EndsWith('$')){
            en=en[..^1];zh=zh[..^1];
            giftSuffix=en.EndsWith(']')&&zh.EndsWith(']');
        }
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
            if(token=="%secretsanta"&&response!=MailScope)return;
            dynamic=true;
            string slot="{"+i+"}";
            en=en.Replace(token,slot);zh=zh.Replace(token,slot);
        }
        // Short greetings are only meaningful with a matching actor. Choices
        // have their own stable response key, including when the speaker changes.
        string? scope=response!=null?"#"+response:Shared(en)?null:actor;
        if(scope==""||--remaining<0)return;
        if(dynamic&&en.Length<=3)return;
        Insert(en,zh,scope,actor,script,part,dynamic);
        if(giftSuffix&&!dynamic&&--remaining>=0)Insert(en+"$",zh,scope,actor,script,part,false);
    }

    private void Insert(string en,string zh,string? scope,string actor,string[]? script,int part,bool dynamic)
    {
        var key=(en,scope);
        if(!lines.TryAdd(key,zh)){
            if(lines[key]!=zh)lines[key]=null;
            if(cues.TryGetValue(key,out var prev))cues[key]=new(actor,script,part,zh,prev);
            return;
        }
        if(scope==null||!scope.StartsWith('#'))cues[key]=new(actor,script,part,zh,null);
        if(!dynamic)return;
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
        string shown=Display(source);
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
        if(actor=="Linus"&&quick is { } script&&MenuTranslation.QuickText(script.En,script.Zh,shown,box) is string answer)
            return answer;
        if(response==null&&Translation.CurrentLine(d) is string line){
            string full=Display(line);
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
        if(d?.TranslationKey is string id&&id.Length==PurchaseKey.Length&&!box.isQuestion&&
           purchase is { } sale&&OfficialText.HasPrefix(id,PurchaseKey,StringComparison.Ordinal)){
            string? result=Translation.Fill(sale.En,sale.Zh,shown,PurchaseKey,parameter);
            return common==null||common==result?result:null;
        }
        if(response==null&&box.isQuestion&&box.responses is {Length:>0}&&
           box.responses[0]?.responseKey is {Length:>0} first&&Find(shown,null,"?"+first,parameter) is string prompt)
            return common==null||common==prompt?prompt:null;
        return Find(shown,actor,response,parameter,common,box.isQuestion?null:d);
    }

    private static string Display(string s)=>MenuTranslation.Key(s.Replace('^',' ')).TrimEnd('{').TrimEnd();

    // Only an actual, already-parsed conversation can distinguish conflicting
    // readings. Do not construct dialogue, advance it, or run any side effects.
    private string? Disambiguate((string Text,string? Scope) key,string? actor,Dialogue? d,Func<string,int,string,string?> parameter)
    {
        if(string.IsNullOrEmpty(actor)||d?.dialogues is not {Count:>0 and <=MaxPages}||
           Translation.CurrentLine(d)==null||!cues.TryGetValue(key,out var cue))return null;
        string? result=null;
        string? emotion=d.CurrentEmotionSetExplicitly?d.CurrentEmotion:null;
        int budget=MaxCandidates;
        for(;cue!=null;cue=cue.Next){
            if(--budget<0)return null;
            if(cue.Actor!=actor)continue;
            if(cue.Script is not { } script)return null;
            if(cue.Part!=2*d.currentDialogueIndex||script.Length!=2*d.dialogues.Count-1)continue;
            if(emotion!=null&&emotion!="$neutral"&&!MatchesEmotion(script[cue.Part],emotion))continue;
            if(!Matches(script,d,parameter))continue;
            if(result!=null&&result!=cue.Zh)return null;
            result=cue.Zh;
        }
        return result;
    }

    private static bool MatchesEmotion(string line,string emotion)
    {
        int start=line.IndexOf('$');
        if(start<0||!line.AsSpan(start).StartsWith(emotion))return false;
        int end=start+emotion.Length;
        return end==line.Length||!char.IsLetterOrDigit(line[end]);
    }

    private static bool Matches(string[] script,Dialogue d,Func<string,int,string,string?> parameter)
    {
        for(int i=0;i<d.dialogues.Count;i++){
            if(i==d.currentDialogueIndex)continue;
            if(d.dialogues[i]?.Text is not {Length:>0 and <=4096} text)return false;
            string expected=script[2*i];
            // Already displayed lines have lost their gift command. Future
            // lines can still contain the literal IDs and substitution tokens.
            if(i<d.currentDialogueIndex&&expected.Contains('['))expected=Gift.Replace(expected,"");
            expected=Clean(expected);
            string actual=Clean(Display(text));
            if(expected==actual)continue;
            if(expected.Contains('{')||expected.Contains('}'))return false;
            for(int j=0;j<Variables.Length;j++)
                if(expected.Contains(Variables[j]))expected=expected.Replace(Variables[j],"{"+j+"}");
            if(Translation.Fill(expected,"ok",actual,"",parameter)==null)return false;
        }
        return true;
    }

    internal string? Find(string shown,string? actor,string? response,Func<string,int,string,string?> parameter,string? result=null,Dialogue? dialogue=null)
    {
        if(remaining<0||shown.Length is 0 or >4096||shown.Contains('{'))return null;
        string? scope=response==null?actor:"#"+response;
        if(scope!=null&&lines.TryGetValue((shown,scope),out var local)){
            local??=Disambiguate((shown,scope),actor,dialogue,parameter);
            if(local==null||result!=null&&result!=local)return null;
            result=local;
        }
        if(response==null&&lines.TryGetValue((shown,null),out var common)){
            common??=Disambiguate((shown,null),actor,dialogue,parameter);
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
                var key=(rule.En,rule.Scope);
                if(lines[key]==null){
                    var zh=Disambiguate(key,actor,dialogue,parameter);
                    if(zh==null||(match=Translation.Fill(rule.En,zh,shown,"",parameter))==null)return null;
                }
                if(result!=null&&result!=match)return null;
                result=match;
            }
        }
        return result;
    }

    internal static string Variable(int slot)=>Variables[slot];

    // Content Patcher's Mail.json joins these pairs around an attachment ID
    // or a shop item. Never index either half alone, even in a partial pack.
    internal void AddMail(string key,string source,string target,IReadOnlyDictionary<string,string> english,
                          IReadOnlyDictionary<string,string> chinese)
    {
        if(remaining<0||!ModTextIndex.HasHan(target)||ModTextIndex.HasHan(source))return;
        string stem=key[^1] is '1' or '2'?key[..^1]:"";
        if(stem is not ("Mail.SophiaThankYouLetter" or "Mail.GuntherGaldoranReward"
                        or "Mail.QiGoldenPIggyBankReward" or "Mail.PurchasedItem")){
            AddLetter(source,target);
            return;
        }
        if(key[^1]!='1')return;
        string next=stem+"2";
        if(!english.TryGetValue(next,out var end)||!chinese.TryGetValue(next,out var translated)||
           end.Length>4096-source.Length||translated.Length>4096-target.Length||
           !ModTextIndex.HasHan(translated)||ModTextIndex.HasHan(end))return;
        translated=translated.Replace("\u200b","");
        if(stem=="Mail.PurchasedItem"){
            if(PurchasePattern(source,end) is string en&&PurchasePattern(target,translated) is string zh)purchase=(en,zh);
            return;
        }
        // The unseen attachment is inserted by the same patch in both languages.
        // Keep a symbolic ID inside the command so the normal checks still apply.
        string command=stem=="Mail.QiGoldenPIggyBankReward"?"%item bigobject":"%item object";
        source=source.TrimEnd();target=target.TrimEnd();
        if(source.EndsWith(command,StringComparison.Ordinal)&&target.EndsWith(command,StringComparison.Ordinal))
            AddLetter(source+" {item} "+end.TrimStart(),target+" {item} "+translated.TrimStart());
    }

    private static string? PurchasePattern(string prefix,string suffix)
    {
        // Keep the shop's {2} item slot and reuse the existing {1} farm slot.
        if(!suffix.EndsWith("$1",StringComparison.Ordinal))return null;
        suffix=suffix[..^2];
        int farm=suffix.IndexOf("%farm",StringComparison.Ordinal);
        if(farm<0)return null;
        string literal=prefix+suffix.Remove(farm,"%farm".Length);
        if(literal.IndexOfAny(Unsafe)>=0||literal.AsSpan().IndexOfAny("%{}@^")>=0)return null;
        return MenuTranslation.Key(prefix+"{2}"+suffix.Replace("%farm","{1}"));
    }

    // Match a letter as one document, never as individual lines of dialogue.
    // [#] separates the mailbox title. A gift must match verbatim on both sides.
    internal void AddLetter(string source,string target)
    {
        static string Body(string text,out string commands)
        {
            int title=text.IndexOf("[#]",StringComparison.Ordinal);
            text=(title>=0?text[..title]:text).TrimEnd();
            commands=Stationery.Match(text).Value;
            text=text[..^commands.Length];
            int start=text.IndexOf("%item ",StringComparison.Ordinal);
            if(start>=0){
                int end=text.IndexOf("%%",start,StringComparison.Ordinal);
                if(end<0)return "";
                commands=text[start..(end+2)]+commands;
                text=text.Remove(start,end+2-start);
            }
            if(text.IndexOfAny(Unsafe)>=0||text.Replace("%secretsanta","").Contains('%'))return "";
            return text.Replace('^',' ');
        }
        string en=Body(source,out var original),zh=Body(target,out var translated);
        if(en.Length>=20&&zh.Length>0&&original==translated)
            AddLine(en,zh,"",MailScope);
    }

    internal string? Letter(string source,LetterViewerMenu letter,Func<string,int,string,string?> parameter)
    {
        if(letter.mailMessage is not {Count:>0 and <=MaxPages} pages||(uint)letter.page>=(uint)pages.Count||
           Display(pages[letter.page])!=Display(source))return null;
        int size=0;
        foreach(string page in pages){
            if(page.Length>4096-size)return null;
            size+=page.Length;
        }
        var text=Find(Display(pages.Count==1?source:string.Concat(pages)),null,MailScope,parameter);
        return text!=null&&pages.Count>1?"全文\n"+text:text;
    }
}
