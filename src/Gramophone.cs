using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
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
    private readonly string modId;
    private string? key;
    private int retries;
    private bool checkedWorld,notified,recordReadOnly;
    internal ListeningDay? Today {get;private set;}
    internal RecordSide? Yesterday {get;private set;}
    internal Gramophone(IModHelper helper,IMonitor log,string modId)
    {
        this.helper=helper;this.log=log;this.modId=modId;
        // Keep the item definition available when learning is off, including during save loading.
        helper.Events.Content.AssetRequested+=Request;
        helper.Events.GameLoop.Saved+=Saved;
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{CancelDelivery();key=null;Today=null;Yesterday=null;checkedWorld=notified=false;};
        helper.ConsoleCommands.Add("dewwords_claim","Claim an undelivered gramophone in your farmhouse or cabin.",Claim);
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
        if(Context.IsSplitScreen)return;
        int day=Game1.Date.TotalDays;
        if(Today?.Day==day){CheckHome();return;}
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
        CheckHome();
    }
    internal static string RecordKey(ulong game,long farmer)=>$"record-{game}-{farmer}";
    private void Saved(object? sender,SavedEventArgs e)
    {
        CancelDelivery();
        if(Context.IsSplitScreen||Today==null||key==null)return;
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
        if(Today==null||Context.IsSplitScreen||!Context.IsPlayerFree||
            Game1.currentLocation is not FarmHouse home||home.NameOrUniqueName!=Game1.player.homeLocation.Value){
            log.Log("Use this command in your own farmhouse or cabin.",LogLevel.Info);
            return;
        }
        if(!Deliver(true))log.Log("Waiting for your cabin and the host's DewWords installation.",LogLevel.Info);
    }

    // A new farmhand may still be creating their character at DayStarted.
    // Retry briefly after control returns. No polling once the cabin is ready.
    internal void CheckHome()
    {
        CancelDelivery();
        if(Context.IsSplitScreen||Deliver(false))return;
        retries=5;
        helper.Events.GameLoop.OneSecondUpdateTicked+=Retry;
    }
    internal void CancelDelivery()
    {
        if(retries==0)return;
        helper.Events.GameLoop.OneSecondUpdateTicked-=Retry;
        retries=0;
    }
    private void Retry(object? sender,OneSecondUpdateTickedEventArgs e)
    {
        if(Context.IsSplitScreen||Today==null){CancelDelivery();return;}
        if(!Context.IsPlayerFree)return;
        if(Deliver(false)){CancelDelivery();return;}
        if(retries>1){retries--;return;}
        CancelDelivery();
        log.LogOnce("Gramophone delivery pending. Re-enter your home. In co-op, check that the host has DewWords.",LogLevel.Info);
    }

    internal static bool OwnCabin(Cabin cabin,Farmer player)=>
        player.isCustomized.Value&&!string.IsNullOrEmpty(player.homeLocation.Value)&&cabin.NameOrUniqueName==player.homeLocation.Value&&
        cabin.owner?.UniqueMultiplayerID==player.UniqueMultiplayerID;

    // A receipt belongs to the resident of this cabin. A move, demolition
    // or reassignment must not transfer the old resident's entitlement.
    internal static bool Received(FarmHouse home,Farmer player)=>home is Cabin
        ?home.modData.TryGetValue(Delivered,out var resident)&&resident==player.UniqueMultiplayerID.ToString(CultureInfo.InvariantCulture)
        :player.modData.ContainsKey(Delivered);
    internal static void MarkDelivered(FarmHouse home,Farmer player)
    {
        if(home is Cabin)home.modData[Delivered]=player.UniqueMultiplayerID.ToString(CultureInfo.InvariantCulture);
        else player.modData[Delivered]="1";
    }

    private bool LegacyItemExists(Farmer player)
    {
        foreach(var item in player.Items)
            if(item is Furniture furniture&&IsGramophone(furniture))return true;
        // A farm opened in single-player can still contain other players' cabins.
        if(!Context.IsMainPlayer||Context.IsMultiplayer||checkedWorld)return false;
        checkedWorld=true;
        foreach(var farmer in Game1.getAllFarmers())
            if(farmer.UniqueMultiplayerID!=player.UniqueMultiplayerID)return false;
        return Utility.doesItemExistAnywhere("(F)"+Id);
    }

    // Only the local resident places furniture, using the game's synchronized
    // fields. A farmhand must be in the live cabin, never a remote map copy.
    private bool Deliver(bool inventory)
    {
        try{
            var player=Game1.player;
            FarmHouse home;
            if(Context.IsMainPlayer){
                home=Utility.getHomeOfFarmer(player);
                if(home==null||home is Cabin)return false;
            }else{
                if(!Context.IsPlayerFree||string.IsNullOrEmpty(player.homeLocation.Value))return false;
                if(Game1.currentLocation is not Cabin cabin||cabin.NameOrUniqueName!=player.homeLocation.Value)return true;
                if(cabin.Root==null||!OwnCabin(cabin,player))return false;
                home=cabin;
            }
            if(Received(home,player)){
                if(inventory)log.Log("Gramophone already delivered.",LogLevel.Info);
                return true;
            }
            if(home is Cabin&&helper.Multiplayer.GetConnectedPlayer(Game1.MasterPlayer.UniqueMultiplayerID)?.GetMod(modId)==null)
                return false;
            if(ExistsAtHome(home)||LegacyItemExists(player)){
                MarkDelivered(home,player);
                log.Log("Existing gramophone found. Delivery restored.",LogLevel.Info);
                return true;
            }
            Place(home,player,inventory);
            return true;
        }catch(Exception ex){
            log.LogOnce("Gramophone unavailable: "+ex.Message,LogLevel.Warn);
            return false;
        }
    }

    private void Place(FarmHouse home,Farmer player,bool inventory)
    {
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
        MarkDelivered(home,player);
        log.Log("Gramophone delivered to "+destination+".",LogLevel.Info);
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
