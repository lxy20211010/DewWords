using System;
using Microsoft.Xna.Framework;
using DewWords;
using StardewValley;
using StardewValley.Objects;

sealed partial class Check
{
    // Keep actual furniture collections without invoking OnAdded on an unloaded farmer.
    private sealed class TestHome:GameLocation{protected override void initNetFields(){}}
    static void PlacementTests()
    {
        var home=new TestHome();
        var furniture=new Furniture{ItemId="1120"};
        furniture.furniture_type.Value=Furniture.table;
        home.furniture.Add(furniture);
        CheckThat(Gramophone.FreeTable(home)==furniture&&!Gramophone.ExistsAtHome(home),"empty table");
        furniture.heldObject.Value=new Furniture{ItemId="1364"};
        CheckThat(Gramophone.FreeTable(home)==null&&!Gramophone.ExistsAtHome(home),"decorative bowl");
        var gramophone=new Furniture{ItemId=Gramophone.Id};
        furniture.heldObject.Value=gramophone;
        CheckThat(Gramophone.ExistsAtHome(home),"missing delivery receipt on table");
        furniture.heldObject.Value=null;
        home.furniture.Add(gramophone);
        CheckThat(Gramophone.ExistsAtHome(home),"missing delivery receipt on floor");

        var entry=new Point(3,7);
        var desk=new Rectangle(4,2,2,2);
        var room=new Rectangle(0,0,8,8);
        bool Walk(Point p)=>room.Contains(p)&&!desk.Contains(p);
        var table=GramophonePlacement.Find(entry,Walk,desk.Contains,_=>throw new Exception("floor checked before table"));
        CheckThat(table.HasValue&&desk.Contains(table.Value),"reachable table");

        bool Clear(Point p)=>!new Rectangle(3,1,4,4).Contains(p);
        var floor=GramophonePlacement.Find(entry,Walk,null,Clear);
        CheckThat(floor.HasValue&&Walk(floor.Value)&&Clear(floor.Value),"occupied table -> clear floor");
        CheckThat(GramophonePlacement.Find(entry,room.Contains,null,_=>true)!=null,"no table -> floor");
        CheckThat(GramophonePlacement.Find(entry,Walk,desk.Contains,_=>true)==table,"stable table choice");
        CheckThat(GramophonePlacement.Find(entry,Walk,null,_=>false)==null,"full house");
        CheckThat(GramophonePlacement.Find(entry,Walk,null,p=>p.Y>=6&&p.X==3)==null,"keep entrance clear");
        CheckThat(GramophonePlacement.Find(new Point(int.MinValue,0),Walk,desk.Contains,Clear)==null,"invalid entry");
        CheckThat(GramophonePlacement.Find(entry,_=>false,null,_=>true)==null,"no visible floor");

        bool Divided(Point p)=>Walk(p)&&p.Y!=4;
        var divided=GramophonePlacement.Find(entry,Divided,desk.Contains,_=>true);
        CheckThat(divided is { Y:>4 },"unreachable table and floor");
        bool Corridor(Point p)=>room.Contains(p)&&(p.X==3&&p.Y>=2||p.Y==2&&p.X>=3);
        CheckThat(GramophonePlacement.Find(entry,Corridor,null,p=>p.X==3)==null,"straight and turning passage");
        var niche=new Point(7,2);
        CheckThat(GramophonePlacement.Find(entry,Corridor,null,p=>p==niche)==niche,"safe alcove at end of passage");
        var center=new Point(3,3);
        CheckThat(GramophonePlacement.Find(entry,room.Contains,null,p=>p==center)==center,"only central spot");
        Console.WriteLine("Gramophone placement: table, floor, blocked passages, custom map and full house OK");
    }
}
