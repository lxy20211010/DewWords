using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Objects;

namespace DewWords;

internal sealed class Gramophone
{
    internal const string Id="DewWords.ValleyEnglish_Gramophone";
    private const string Delivered="DewWords.ValleyEnglish/gramophone";
    private const string Texture="Mods/"+Id;
    // Furniture fields use '/' as the delimiter. The image has eight transparent pixels above the 16x24 art.
    internal const string Definition=@"Pelican Town Gramophone/decor/1 2/1 1/1/0/0/Pelican Town Gramophone/0/Mods\"+Id+"/false";
    private readonly IModHelper helper;
    private readonly IMonitor log;
    private string? key;
    private bool checkedWorld,notified,recordReadOnly;
    internal ListeningDay? Today {get;private set;}
    internal RecordSide? Yesterday {get;private set;}
    internal static bool Solo=>Context.IsMainPlayer&&!Context.IsMultiplayer&&!Context.IsSplitScreen;

    internal Gramophone(IModHelper helper,IMonitor log)
    {
        this.helper=helper;this.log=log;
        // Keep the item definition available when learning is off, including during save loading.
        helper.Events.Content.AssetRequested+=Request;
        helper.Events.GameLoop.Saved+=Saved;
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{key=null;Today=null;Yesterday=null;checkedWorld=notified=false;};
        helper.ConsoleCommands.Add("dewwords_claim","Claim an undelivered gramophone in your farmhouse.",Claim);
    }
    private static void Request(object? sender,AssetRequestedEventArgs e)
    {
        if(e.NameWithoutLocale.IsEquivalentTo(Texture))
            e.LoadFromModFile<Texture2D>("assets/gramophone.png",AssetLoadPriority.Exclusive);
        else if(e.NameWithoutLocale.IsEquivalentTo("Data/Furniture"))
            e.Edit(asset=>asset.AsDictionary<string,string>().Data.TryAdd(Id,Definition));
    }
    internal void StartDay()
    {
        if(!Solo)return;
        int day=Game1.Date.TotalDays;
        if(Today?.Day==day)return;
        Today=new ListeningDay(day);
        if(key==null){
            key=RecordKey(Game1.uniqueIDForThisGame,Game1.player.UniqueMultiplayerID);
            recordReadOnly=false;
            try{
                Yesterday=helper.Data.ReadGlobalData<RecordSide>(key);
                if(Yesterday is {Supported:false})
                    throw new System.IO.InvalidDataException("Unknown or invalid record format.");
            }catch(Exception ex){
                recordReadOnly=true;
                Yesterday=null;
                log.Log("Keeping the original record. New lookups are session-only. "+ex.Message,LogLevel.Warn);
            }
        }
        if(Yesterday?.ValidFor(day)!=true)Yesterday=null;
        Deliver(false);
    }
    internal static string RecordKey(ulong game,long farmer)=>$"record-{game}-{farmer}";
    private void Saved(object? sender,SavedEventArgs e)
    {
        if(!Solo||Today==null||key==null)return;
        var record=Today.Finish();
        Today=null;
        if(record==null&&Yesterday==null)return;
        Yesterday=record;
        if(recordReadOnly)return;
        try{helper.Data.WriteGlobalData(key,record);}
        catch(Exception ex){log.Log("Record available only this session: "+ex.Message,LogLevel.Warn);}
    }
    private void Claim(string command,string[] args)
    {
        if(Today==null||!Context.IsPlayerFree||!Solo||Game1.currentLocation!=Utility.getHomeOfFarmer(Game1.player)){
            log.Log("Use this command at home in single-player.",LogLevel.Info);
            return;
        }
        Deliver(true);
    }
    internal void Deliver(bool inventory)
    {
        var player=Game1.player;
        if(player.modData.ContainsKey(Delivered)){
            if(inventory)log.Log("Gramophone already delivered.",LogLevel.Info);
            return;
        }
        try{
            var home=Utility.getHomeOfFarmer(player);
            if(home==null)return;
            // Older saves can lack the receipt. Check other rooms and storage only once per load.
            if(ExistsAtHome(home)||(!checkedWorld&&Utility.doesItemExistAnywhere("(F)"+Id))){
                player.modData[Delivered]="1";
                log.Log("Existing gramophone found. Delivery restored.",LogLevel.Info);
                return;
            }
            checkedWorld=true;
            var item=ItemRegistry.Create<Furniture>("(F)"+Id,allowNull:true);
            if(item==null||item.getTilesWide()!=1||item.getTilesHigh()!=1)
                throw new InvalidOperationException("Check the gramophone furniture asset.");
            string destination="backpack";
            if(inventory){
                if(!player.addItemToInventoryBool(item,false)){
                    log.Log("Make room in your backpack first.",LogLevel.Info);
                    return;
                }
            }else if(!GramophonePlacement.TryPlace(home,item,out destination)){
                if(!notified){
                    Game1.showGlobalMessage("DewWords: Clear a table or some floor space, then re-enter your home.");
                    log.Log("No safe spot for the gramophone. Clear space and re-enter, or use dewwords_claim at home.",LogLevel.Info);
                    notified=true;
                }
                return;
            }
            player.modData[Delivered]="1";
            log.Log("Gramophone delivered to "+destination+".",LogLevel.Info);
        }catch(Exception ex){log.LogOnce("Gramophone unavailable: "+ex.Message,LogLevel.Warn);}
    }
    internal static bool ExistsAtHome(GameLocation home)
    {
        foreach(var f in home.furniture)
            if(IsGramophone(f))return true;
        return false;
    }
    internal static Furniture? FreeTable(GameLocation home)
    {
        foreach(var f in home.furniture)
            if(f.IsTable()&&f.heldObject.Value==null)return f;
        return null;
    }
    internal static bool IsGramophone(Furniture? item)=>item?.ItemId==Id||
        item?.heldObject.Value is Furniture held&&held.ItemId==Id;

    internal static bool TargetsGramophone(GameLocation location,Vector2 tile,Point farmer)
    {
        if(Math.Abs(tile.X-farmer.X)>1||Math.Abs(tile.Y-farmer.Y)>1||location.furniture.Count==0)return false;
        return IsGramophone(location.GetFurnitureAt(tile))&&!location.objects.ContainsKey(tile)&&location.isCharacterAtTile(tile)==null;
    }
}
