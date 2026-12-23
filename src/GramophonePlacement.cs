using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;

namespace DewWords;

internal static class GramophonePlacement
{
    private static readonly Point[] Steps={new(0,-1),new(1,0),new(0,1),new(-1,0)};

    internal static bool TryPlace(FarmHouse home,Furniture item,out string destination)
    {
        destination="";
        var entry=home.getEntryLocation();
        var map=home.map;
        if(map==null)return false;
        var back=map.GetLayer("Back");
        var buildings=map.GetLayer("Buildings");
        if(back==null||buildings==null)return false;
        var tiles=back.Tiles;
        var front=map.GetLayer("Front");
        int width=Math.Min(back.LayerWidth,buildings.LayerWidth),height=Math.Min(back.LayerHeight,buildings.LayerHeight);
        bool Inside(Point p)=>(uint)p.X<width&&(uint)p.Y<height;
        bool Floor(Point p)=>Inside(p)&&tiles?[p.X,p.Y] is {TileIndex:>=0,TileSheet:not null} tile&&
            (tile.TileIndex!=0||tile.TileSheet.Id!="indoor");
        bool Visible(Point p)=>Floor(p)&&
            (front==null||p.X>=front.LayerWidth||p.Y>=front.LayerHeight||front.Tiles[p.X,p.Y]==null);
        bool Walkable(Point p)
        {
            if(!Floor(p)||home.IsTileBlockedBy(p.ToVector2(),CollisionMask.All,CollisionMask.All))return false;
            foreach(var warp in home.warps)if(warp.X==p.X&&warp.Y==p.Y)return false;
            return !tiles[p.X,p.Y].Properties.ContainsKey("TouchAction");
        }
        Furniture? table=null;
        bool TableAt(Point p)
        {
            if(!Visible(p))return false;
            var tile=p.ToVector2();
            var f=home.GetFurnitureAt(tile);
            if(f==null||!f.IsTable()||f.heldObject.Value!=null||home.objects.ContainsKey(tile)||home.isCharacterAtTile(tile)!=null)return false;
            table=f;
            return true;
        }
        bool Reserved(Point p)=>Inside(p)&&(home.objects.ContainsKey(p.ToVector2())||home.GetFurnitureAt(p.ToVector2())!=null||
            home.doors.ContainsKey(p)||home.doesTileHaveProperty(p.X,p.Y,"Action","Buildings")!=null||
            home.doesTileHaveProperty(p.X,p.Y,"TouchAction","Back")!=null);
        bool CanPlace(Point p)
        {
            if(!Visible(p)||Reserved(p))return false;
            foreach(var step in Steps)if(Reserved(p+step))return false;
            foreach(var warp in home.warps)
                if(Math.Abs((long)warp.X-p.X)<=1&&Math.Abs((long)warp.Y-p.Y)<=1)return false;
            return item.canBePlacedHere(home,p.ToVector2(),CollisionMask.All,showError:false);
        }

        if(!Walkable(entry)&&Game1.currentLocation==home)entry=Game1.player.TilePoint;
        var spot=Find(entry,Walkable,Gramophone.FreeTable(home)==null?null:TableAt,CanPlace);
        if(spot==null)return false;
        if(table!=null){
            table.SetHeldObject(item);
            destination="farmhouse table";
        }else{
            item.InitializeAtTile(spot.Value.ToVector2());
            home.furniture.Add(item);
            destination="farmhouse floor "+spot.Value;
        }
        return true;
    }

    // Only explore tiles a player can reach. Stop at the first accessible table.
    internal static Point? Find(Point entry,Func<Point,bool> walkable,Func<Point,bool>? tableAt,Func<Point,bool> canPlace)
    {
        if(!walkable(entry))return null;
        var reached=new HashSet<Point>{entry};
        var queue=new Queue<Point>();
        queue.Enqueue(entry);
        while(queue.TryDequeue(out var p)){
            foreach(var step in Steps){
                var next=p+step;
                if(reached.Contains(next))continue;
                if(!walkable(next)){
                    if(tableAt?.Invoke(next)==true)return next;
                    continue;
                }
                reached.Add(next);
                queue.Enqueue(next);
            }
        }
        Point? middle=null;
        foreach(var tile in reached){
            if(Math.Abs(tile.X-entry.X)+Math.Abs(tile.Y-entry.Y)<=2)continue;
            // Every adjacent path must stay connected around the new 1x1 obstacle.
            int paths=0,corners=0;
            for(int i=0;i<Steps.Length;i++){
                var side=tile+Steps[i];
                if(!reached.Contains(side))continue;
                paths++;
                var turn=Steps[(i+1)%Steps.Length];
                if(reached.Contains(tile+turn)&&reached.Contains(side+turn))corners++;
            }
            if(corners<paths-1||(paths==4&&middle!=null)||!canPlace(tile))continue;
            if(paths<4)return tile;
            middle=tile;
        }
        return middle;
    }
}
