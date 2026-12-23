using System;
using System.Text;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Quests;

namespace DewWords;

// Called only on demand. Use the board's chosen random parts and rewards.
// The game's quest getters may generate new text or advance the RNG.
internal static class QuestTranslation
{
    private const string Prefix=@"Strings\StringsFromCSFiles:";
    private static OfficialText? templates,names,monsters;

    internal static void Clear()=>templates=names=monsters=null;

    internal static string? Resolve(Quest quest)
    {
        var parts=quest switch{
            ItemDeliveryQuest q=>q.parts,
            ResourceCollectionQuest q=>q.parts,
            FishingQuest q=>q.parts,
            SlayMonsterQuest q=>q.parts,
            _=>null
        };
        if(parts==null)return null;
        try{
            if(parts.Count is >0 and <=32&&!string.IsNullOrWhiteSpace(quest._questDescription)
                &&Render(parts,false)==quest._questDescription&&Render(parts,true) is string zh
                &&!string.IsNullOrWhiteSpace(zh))return zh.Trim();
            return Summary(quest);
        }
        catch(Exception){return null;} // Keep malformed third-party quests from breaking lookup.
    }

    private static string? Render(NetDescriptionElementList parts,bool chinese)
    {
        var result=new StringBuilder();
        foreach(var part in parts){
            if(Expand(part,chinese,0) is not string text||result.Length+text.Length>8192)return null;
            result.Append(text);
        }
        return result.ToString();
    }

    internal static string? Expand(DescriptionElement part,bool chinese,int depth)
    {
        // Cap recursion for malformed or cyclic modded descriptions.
        if(depth>5||part==null||part.substitutions is not {Count:<=4} args)return null;
        string key=part.translationKey;
        if(string.IsNullOrWhiteSpace(key))return "";
        if(!OfficialText.HasPrefix(key,Prefix))return null;
        string id=key[Prefix.Length..];
        string? text=Read(ref templates,"Strings/StringsFromCSFiles",id,chinese);
        if(text==null)return null;
        if(text.Contains('$'))text=Game1.content.PreprocessString(text);
        if(args.Count==0)return id.StartsWith("Dialogue.cs.7",StringComparison.Ordinal)||
            id.StartsWith("Dialogue.cs.8",StringComparison.Ordinal)?text.Replace('/',' ').TrimStart(' '):text;

        var values=new object[args.Count];
        for(int i=0;i<args.Count;i++){
            object? value=args[i] switch{
                DescriptionElement nested=>Expand(nested,chinese,depth+1),
                StardewValley.Object item=>ObjectName(item.ItemId,chinese),
                Monster monster=>MonsterName(monster.name.Value,chinese),
                NPC npc=>Read(ref names,"Strings/NPCNames",npc.name.Value,chinese),
                int or string=>args[i],
                _=>null
            };
            if(value==null)return null;
            values[i]=value;
        }
        try{return string.Format(text,values);}
        catch(FormatException){return null;}
    }

    private static string? Read(ref OfficialText? source,string file,string? id,bool chinese)
    {
        if(string.IsNullOrEmpty(id))return null;
        try{source??=new OfficialText(file);}
        catch(ContentLoadException){return null;}
        return (chinese?source.Chinese:source.English).TryGetValue(id,out var text)?text:null;
    }

    private static string? ObjectName(string? id,bool chinese)
    {
        if(string.IsNullOrEmpty(id))return null;
        if(id.StartsWith("(O)",StringComparison.Ordinal))id=id[3..];
        if(Pickups.NameKey(id) is not string key)return null;
        var objects=Pickups.Names;
        return (chinese?objects.Chinese:objects.English).TryGetValue(key,out var text)?text:null;
    }

    private static string? MonsterName(string? id,bool chinese)
    {
        if(id=="Frost Jelly")return Read(ref templates,"Strings/StringsFromCSFiles","SlayMonsterQuest.cs.13772",chinese);
        string? data=Read(ref monsters,"Data/Monsters",id,chinese);
        return data==null?null:data[(data.LastIndexOf('/')+1)..];
    }

    // A summary stays distinguishable from an exact translation when the
    // on-screen English has been edited by another mod.
    private static string? Summary(Quest quest)
    {
        var (action,target,what,count,gold)=quest switch{
            ItemDeliveryQuest q=>("送交",q.target.Value,ObjectName(q.ItemId.Value,true),q.number.Value,q.moneyReward.Value),
            ResourceCollectionQuest q=>("收集",q.target.Value,ObjectName(q.ItemId.Value,true),q.number.Value,q.reward.Value),
            FishingQuest q=>("钓取",q.target.Value,ObjectName(q.ItemId.Value,true),q.numberToFish.Value,q.reward.Value),
            SlayMonsterQuest q=>("击杀",q.target.Value,MonsterName(q.monsterName.Value,true),q.numberToKill.Value,q.reward.Value),
            _=>default
        };
        string? who=Read(ref names,"Strings/NPCNames",target,true);
        if(string.IsNullOrWhiteSpace(what)&&string.IsNullOrWhiteSpace(who))return null;
        string summary="任务摘要";
        if(!string.IsNullOrWhiteSpace(who))summary+="\n委托人："+who;
        if(!string.IsNullOrWhiteSpace(what))summary+="\n"+action+" "+what+(count>0?" × "+count:"");
        if(gold>0)summary+="\n报酬："+gold+" 金";
        return summary;
    }
}
