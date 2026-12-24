using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData.Objects;
using DewWords;

internal static class PickupTests
{
    private sealed class Counter:IHudBlit
    {
        public float Opacity {get;set;}
        public int MinX=int.MaxValue,MinY=int.MaxValue,MaxX,MaxY;
        public void Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb){
            MinX=Math.Min(MinX,x);MinY=Math.Min(MinY,y);MaxX=Math.Max(MaxX,x+w);MaxY=Math.Max(MaxY,y+h);
        }
    }
    static void Check(bool ok,string label){if(!ok)throw new Exception("Pickup "+label);}
    internal static void Run(string gameDir)
    {
        var oldContent=Game1.content;var oldData=Game1.objectData;var oldMessages=Game1.hudMessages;
        var small=Game1.smallFont;var dialogue=Game1.dialogueFont;
        using var local=new LocalizedContentManager(new GameServiceContainer(),Path.Combine(gameDir,"Content"));
        try{
            Game1.content=local;
            Game1.objectData=local.Load<Dictionary<string,ObjectData>>("Data/Objects");
            var lang=LocalizedContentManager.CurrentLanguageCode;
            var overlay=new Pickups();
            overlay.Prepare(new MenuTranslation());
            Check(overlay.Name("388","Wood")=="木材","plain name");
            var item=Game1.objectData["388"];
            string original=item.DisplayName;
            item.DisplayName=original.Replace('\\','/');
            Check(overlay.Name("388","Wood")=="木材","forward-slash token");
            item.DisplayName=original.Replace("Objects:","Other:");
            Check(overlay.Name("388","Wood")==null,"unrelated object token");
            item.DisplayName=original;
            Check(overlay.Name("770","Mixed Seeds")=="混合种子","geode reward");
            Check(overlay.Name("24","Parsnip")=="防风草","food");
            Check(overlay.Name("771","Fiber")=="纤维","resource");
            Check(overlay.Name("340","Tulip Honey")==null,"custom flavor");
            Check(overlay.Name("388","custom Wood")==null&&overlay.Name("unknown","Wood")==null,"omissions");
            Check(LocalizedContentManager.CurrentLanguageCode==lang,"no language changes");
            Game1.hudMessages=new();
            Check(!overlay.HasLabels(),"idle");
            var art=new Artwork("src/assets/type.bin",out _);
            var sink=new Counter();
            Game1.smallFont=Game1.dialogueFont=new SpriteFont(null!,new(){new Rectangle(0,0,8,24)},new(){new Rectangle(0,0,8,24)},new(){'x'},24,0,new(){new Vector3(0,8,0)},'x');
            var wood=new StardewValley.Object(){ItemId="388"};
            var m=new HUDMessage("Wood"){messageSubject=wood,number=2,transparency=.75f};
            Game1.hudMessages.Add(m);
            Check(overlay.HasLabels(),"pickup detected");
            overlay.DrawStack(sink,art,1600,900,0,900);
            Check(sink.MinX==182&&sink.MinY==740&&sink.Opacity==.75f,"aligned with native HUD");
            m.number=8;
            int end=sink.MaxX;
            for(int j=0;j<10000;j++)overlay.DrawStack(sink,art,1600,900,0,900);
            var before=GC.GetAllocatedBytesForCurrentThread();
            for(int j=0;j<100000;j++)overlay.DrawStack(sink,art,1600,900,0,900);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            Check(allocated==0&&sink.MaxX==end&&m.message=="Wood"&&m.number==8,"steady-state draw and stacking");
            Game1.hudMessages.Add(new HUDMessage("x"){noIcon=true});
            Game1.hudMessages.Add(new HUDMessage("x"));
            sink=new Counter();
            overlay.DrawStack(sink,art,1200,900,12,900);
            Check(sink.MinX==194&&sink.MinY==740-48-112-88,"stacked rows, narrow screen");
            sink=new Counter();
            overlay.DrawStack(sink,art,200,900,0,900);
            Check(sink.MaxX==0,"no clipping");
            m.transparency=0;Check(!overlay.HasLabels(),"fade");
            m.transparency=1;wood.bigCraftable.Value=true;Check(!overlay.HasLabels(),"large craftable");
            Game1.hudMessages.Clear();
            Check(!overlay.HasLabels(),"expired");
            var warning=new HUDMessage("Inventory Full",3){transparency=.6f};
            Game1.hudMessages.Add(warning);
            Check(overlay.HasLabels(),"backpack warning without item");
            sink=new Counter();
            overlay.DrawStack(sink,art,1600,900,0,900);
            Check(sink.MinY==740&&sink.Opacity==.6f&&sink.MaxX-sink.MinX==art.Length("物品栏已满",2)+44,"inventory warning placement");
            warning.message="Inventory Full!";
            Check(!overlay.HasLabels(),"no approximate matches");
            foreach(string text in new[]{"Remove all items from the renovation area.","Dismount before entering",
                "That Building Is Full","Can't be planted here.","Needs more space to deploy.","Only works in Cellar."}){
                warning.message=text;
                Check(overlay.HasLabels(),text);
            }
            warning.message="Out of water";
            Check(overlay.HasLabels(),"related red warning");
            warning.noIcon=true;
            Check(!overlay.HasLabels(),"no synthetic icon rows");
            warning.noIcon=false;
            Game1.hudMessages.Add(new HUDMessage("Mixed Seeds"){messageSubject=new StardewValley.Object(){ItemId="770"},number=10,transparency=1});
            sink=new Counter();
            overlay.DrawStack(sink,art,1600,900,0,900);
            Check(sink.MinY==628&&sink.MaxY>800,"stacked pickup and warning");
            before=GC.GetAllocatedBytesForCurrentThread();
            for(int j=0;j<20000;j++)overlay.DrawStack(sink,art,1600,900,0,900);
            Check(GC.GetAllocatedBytesForCurrentThread()==before,"cached pickup and notice allocations");
            overlay.Clear();
            Console.WriteLine($"Pickups: native object data, localization, stacking, bounds and cached drawing OK, 100k iterations {allocated} bytes");
        }finally{
            Game1.content=oldContent;Game1.objectData=oldData;Game1.hudMessages=oldMessages;
            Game1.smallFont=small;Game1.dialogueFont=dialogue;
        }
    }
}
