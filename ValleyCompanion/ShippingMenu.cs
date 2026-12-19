using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyCompanion;

internal sealed class ShippingMenu : IClickableMenu
{
    private readonly ModEntry mod;
    private List<Item> items = new();
    private Item? hovered;
    private string status = "Click backpack items to ship. Click queued items to retrieve before bedtime.";
    private int cell, gridX, gridY, bagY, rows, page;
    private int PageSize => rows * 12;
    private int Pages => Math.Max(1, (items.Count + PageSize - 1) / PageSize);
    private Rectangle Previous => new(gridX, bagY - 48, 60, 32);
    private Rectangle Next => new(gridX + 220, bagY - 48, 60, 32);
    private Rectangle Slot(int i, bool bag) => new(gridX + i % 12 * cell, (bag ? bagY : gridY) + i / 12 * cell, cell - 3, cell - 3);
    internal ShippingMenu(ModEntry mod) : base(0, 0, 0, 0, true) { this.mod = mod; Resize(); Refresh(); }
    private void Resize()
    {
        width = Math.Min(1000, Game1.uiViewport.Width - 32); height = Math.Min(850, Game1.uiViewport.Height - 32);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2; yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        cell = Math.Min(64, (width - 64) / 12); gridX = xPositionOnScreen + (width - 12 * cell) / 2;
        gridY = yPositionOnScreen + 128; bagY = yPositionOnScreen + height - cell * 3 - 54;
        rows = Math.Max(1, (bagY - gridY - 60) / cell);
        initializeUpperRightCloseButton();
    }
    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) { Resize(); Refresh(); }
    private void Refresh()
    {
        items = Game1.getFarm().getShippingBin(Game1.player).Where(i => i != null).OrderBy(i => i.DisplayName).ThenByDescending(i => i.Quality).ToList();
        page = Math.Clamp(page, 0, Pages - 1);
    }
    private bool Transfer(int x, int y, bool one)
    {
        for (int i = 0; i < PageSize && page * PageSize + i < items.Count; i++)
            if (Slot(i, false).Contains(x, y))
            {
                Item item = items[page * PageSize + i]; string name = item.DisplayName;
                int moved = EasyShipping.Retrieve(Game1.player, item, one);
                status = moved > 0 ? $"Retrieved {moved} {name}." : "Backpack full; the shipment stays in the bin.";
                Refresh(); return true;
            }
        for (int i = 0; i < Math.Min(36, Game1.player.MaxItems); i++)
            if (Slot(i, true).Contains(x, y) && Game1.player.Items.ElementAtOrDefault(i) is Item item)
            {
                string? reason = EasyShipping.BlockReason(item, mod.Config.ProtectBundleShipping);
                if (reason != null) { status = reason; return true; }
                string name = item.DisplayName;
                int moved = EasyShipping.Ship(Game1.player, i, one, mod.Config.ProtectBundleShipping);
                status = $"Queued {moved} {name} for tonight. Click it above to undo.";
                if (moved > 0) Game1.playSound("Ship");
                Refresh(); return true;
            }
        return false;
    }
    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (Previous.Contains(x,y)) { page = Math.Max(0,page-1); return; }
        if (Next.Contains(x,y)) { page = Math.Min(Pages-1,page+1); return; }
        if (!Transfer(x,y,false)) base.receiveLeftClick(x,y,playSound);
    }
    public override void receiveRightClick(int x,int y,bool playSound = true) => Transfer(x,y,true);
    public override void receiveScrollWheelAction(int direction) => page = Math.Clamp(page + (direction > 0 ? -1 : 1), 0, Pages - 1);
    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.PageDown) page = Math.Min(Pages-1,page+1);
        else if (key == Keys.PageUp) page = Math.Max(0,page-1);
        else base.receiveKeyPress(key);
    }
    public override void performHoverAction(int x,int y)
    {
        hovered = null;
        for(int i=0;i<PageSize && page*PageSize+i<items.Count;i++) if(Slot(i,false).Contains(x,y)) hovered=items[page*PageSize+i];
        for(int i=0;i<Math.Min(36,Game1.player.MaxItems);i++) if(Slot(i,true).Contains(x,y)) hovered=Game1.player.Items.ElementAtOrDefault(i);
    }
    private static void Text(SpriteBatch b,string text,int x,int y,Color color,float scale=1) => b.DrawString(Game1.smallFont,text,new Vector2(x,y),color,0,Vector2.Zero,scale,SpriteEffects.None,1);
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.6f);
        b.Draw(Game1.staminaRect,new Rectangle(xPositionOnScreen,yPositionOnScreen,width,height),new Color(24,42,34));
        b.DrawString(Game1.dialogueFont,"Ship from Anywhere",new Vector2(xPositionOnScreen+24,yPositionOnScreen+18),Color.LightGoldenrodYellow);
        Text(b,$"Tonight's estimate: {EasyShipping.Estimate(Game1.player):N0}g",xPositionOnScreen+470,yPositionOnScreen+28,Color.Gold,.9f);
        Text(b,"QUEUED FOR TONIGHT - click to retrieve",gridX,yPositionOnScreen+74,Color.White,.85f);
        Text(b,$"Left click: stack | Right click: one | Bundle protection: {(mod.Config.ProtectBundleShipping ? "ON" : "OFF")}",gridX,yPositionOnScreen+100,Color.LightGoldenrodYellow,.75f);
        for(int i=0;i<PageSize;i++)
        {
            Rectangle rect=Slot(i,false); b.Draw(Game1.staminaRect,rect,new Color(60,79,62));
            if(page*PageSize+i<items.Count) items[page*PageSize+i].drawInMenu(b,new Vector2(rect.X,rect.Y),cell/64f);
        }
        b.Draw(Game1.staminaRect,Previous,new Color(63,85,64)); Text(b,"Prev",Previous.X+6,Previous.Y+5,Color.White,.65f);
        b.Draw(Game1.staminaRect,Next,new Color(63,85,64)); Text(b,"Next",Next.X+6,Next.Y+5,Color.White,.65f);
        Text(b,$"Page {page+1}/{Pages}",gridX+78,bagY-44,Color.White,.85f);
        Text(b,"BACKPACK - click to ship",gridX+330,bagY-40,Color.LightGoldenrodYellow,.85f);
        for(int i=0;i<36;i++)
        {
            Rectangle rect=Slot(i,true); b.Draw(Game1.staminaRect,rect,i<Game1.player.MaxItems?new Color(73,79,60):new Color(30,43,36));
            if(i<Game1.player.MaxItems && Game1.player.Items.ElementAtOrDefault(i) is Item item) item.drawInMenu(b,new Vector2(rect.X,rect.Y),cell/64f);
        }
        Text(b,status,xPositionOnScreen+24,yPositionOnScreen+height-32,Color.LightGoldenrodYellow,.7f);
        base.draw(b);
        if(hovered != null) IClickableMenu.drawToolTip(b,hovered.getDescription(),$"{hovered.DisplayName} - {Math.Max(0,hovered.sellToStorePrice(Game1.player.UniqueMultiplayerID))* (long)hovered.Stack:N0}g",hovered);
        drawMouse(b);
    }
}
