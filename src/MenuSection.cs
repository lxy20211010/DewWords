using StardewValley.Menus;

namespace DewWords;

// Classify only text actually drawn during an explicit lookup. Never enumerate
// hidden stock, undiscovered rewards or an order's unrendered objectives.
internal readonly record struct MenuSection(string? Title=null,bool Secondary=false,int Tip=0,bool Rewrap=false)
{
    internal bool IsTip=>Tip>0;
    internal bool Whole=>IsTip||Title!=null;
    internal int Order=>IsTip?-1:Secondary?1:0;

    internal static IClickableMenu? VisiblePage(IClickableMenu? menu)
    {
        if(menu is GameMenu {pages:{Count:>0}} game&&(uint)game.currentTab<(uint)game.pages.Count)menu=game.GetCurrentPage();
        return menu is CollectionsPage {letterviewerSubMenu:{ } letter}?letter:menu;
    }

    internal static MenuSection Identify(IClickableMenu? menu,string text,float x,float y,bool pixel,int tip)
    {
        // Shops draw the merchant with exactly the same helper as an item tooltip.
        if(menu is ShopMenu shop){
            if(!string.IsNullOrWhiteSpace(shop.potraitPersonDialogue)&&
                SameText(text,shop.potraitPersonDialogue))return new("店主对话",true,Rewrap:true);
            return tip!=0?new("物品说明",Tip:tip,Rewrap:true):new("在售商品");
        }
        // Animal name and description are drawn through different APIs on the same card.
        if(menu is PurchaseAnimalsMenu {onFarm:false,hovered:not null})return new("动物说明");
        if(tip!=0)return menu is Toolbar?new("物品说明",Tip:tip,Rewrap:true):new(Tip:tip);

        switch(menu){
            case SpecialOrdersBoard board when board.width>0:
                // Choose One is a shared SpriteText heading. Keep it with the first
                // visible notice, including when the board only has a right order.
                bool right=board.leftOrder==null&&board.rightOrder!=null||
                    !pixel&&board.rightOrder!=null&&x>=board.xPositionOnScreen+board.width/2;
                return right?new("右侧委托",true,Rewrap:true):new("左侧委托",Rewrap:true);
            case LevelUpMenu {isProfessionChooser:true,rightProfession:{ } choice}:
                return x>=choice.bounds.Left&&y>=choice.bounds.Top?new("右侧职业",true):new("左侧职业");
            case DialogueBox {isQuestion:true,responses:{ } answers}:
                foreach(var answer in answers)
                    if(answer?.responseText is string line&&SameText(text,line))return new("回答选项",true);
                return new("问题");
            case ProfileMenu profile when profile._itemDisplayRect.Width>0:
                return x>=profile._itemDisplayRect.Left?new("礼物记录",true):new("人物资料");
            case CarpenterMenu {onFarm:false,ingredients:{Count:>0} materials}:
                // Object.DisplayName reloads the name. Reuse what the game just drew.
                foreach(var item in materials)
                    if((item is StardewValley.Object obj?obj.displayName:item?.DisplayName)==text)return new("所需材料",true);
                return new("建筑说明");
            case LetterViewerMenu:return new("信件");
            case QuestLog:return new("任务日志");
            case InventoryPage:return new("农场信息");
            case SocialPage or AnimalPage or SkillsPage or CollectionsPage or ItemListMenu or ShippingMenu:
            case LevelUpMenu or Billboard or MenuWithInventory or CraftingPage or JunimoNoteMenu or AnimalQueryMenu or PondQueryMenu:
                return new("谷语");
            default:return default;
        }
    }

    // The game wraps prose to narrow cards. Rejoin only continuation lines
    // for display. Keep paragraph breaks, indentation and signatures intact.
    internal string DisplayText(string text)
    {
        if(!Rewrap||!text.Contains('\n'))return text;
        char[]? copy=null;
        for(int i=1;i+1<text.Length;i++){
            if(text[i]!='\n'||text[i-1]=='\n'||char.IsWhiteSpace(text[i+1])||text[i+1] is '-' or '—')continue;
            (copy??=text.ToCharArray())[i]=' ';
        }
        return copy==null?text:new string(copy);
    }

    private static bool SameText(string text,string original)
    {
        // Drawing can replace spaces with soft wraps. Do not flatten the stored text.
        int i=0;
        foreach(char c in text){
            if(char.IsWhiteSpace(c))continue;
            while(i<original.Length&&(char.IsWhiteSpace(original[i])||original[i]=='^'))i++;
            if(i>=original.Length||c!=original[i++])return false;
        }
        while(i<original.Length&&(char.IsWhiteSpace(original[i])||original[i]=='^'))i++;
        return i==original.Length;
    }
}

internal readonly record struct MenuField(string Text,MenuSection Section=default,float Top=0);
