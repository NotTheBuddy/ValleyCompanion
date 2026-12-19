using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyCompanion;

internal sealed class JournalMenu : IClickableMenu
{
    private static readonly string[] Tabs = { "Museum", "Cavern", "Today", "Stock", "Money", "Bundles", "Yesterday" };
    private readonly ModEntry mod;
    private readonly string? sleep;
    private JournalView view;
    private FarmJournal.Page page = new("", new());
    private int offset;
    private string message = "";
    private const int RowHeight = 80;
    private static readonly Color Panel = new(26, 43, 38), Stripe = new(42, 64, 56), Leaf = new(65, 107, 72);
    private int X => xPositionOnScreen + 18;
    private int Y => yPositionOnScreen;
    private int Inner => width - 36;
    private int Visible => Math.Max(1, (height - 206) / RowHeight);
    private Rectangle Tab(int i) => new(X + i * Inner / Tabs.Length, Y + 55, Inner / Tabs.Length - 3, 35);
    private Rectangle Line(int i) => new(X, Y + 130 + RowHeight * i, Inner, RowHeight - 3);
    private Rectangle ActionBox(Rectangle line) => new(line.Right - 106, line.Y + 19, 98, 34);
    private Rectangle Previous => new(X, Y + height - 46, 66, 30);
    private Rectangle Next => new(X + 70, Previous.Y, 66, 30);
    private Rectangle Special => new(X + Inner - 159, Previous.Y, 159, 30);
    internal JournalMenu(ModEntry mod, JournalView view, string? sleep = null) : base(0,0,0,0,true)
    {
        this.mod = mod; this.view = view; this.sleep = sleep;
        Resize(); Refresh();
    }
    private void Resize()
    {
        width = Math.Min(1080, Game1.uiViewport.Width - 24);
        height = Math.Min(808, Game1.uiViewport.Height - 24);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2; yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        initializeUpperRightCloseButton();
    }
    private void Refresh()
    {
        page = view switch
        {
            JournalView.Museum => CollectionGuide.Exhibits(), JournalView.Money => CollectionGuide.Money(mod.Journal),
            JournalView.Bundles => CollectionGuide.BundleWatch(), JournalView.Yesterday => mod.Journal.Yesterday(),
            _ => mod.Journal.Haul(view)
        };
        offset = Math.Clamp(offset, 0, Math.Max(0, page.Rows.Count - Visible));
    }
    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) { Resize(); Refresh(); }
    private void Switch(int index) { view = (JournalView)index; offset = 0; message = ""; Refresh(); }
    private void Scroll(int delta) => offset = Math.Clamp(offset + delta, 0, Math.Max(0, page.Rows.Count - Visible));
    public override void receiveScrollWheelAction(int direction) => Scroll(direction > 0 ? -2 : 2);
    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Left or Keys.Right) Switch(((int)view + (key == Keys.Left ? Tabs.Length - 1 : 1)) % Tabs.Length);
        else if (key is Keys.Down or Keys.Up) Scroll(key == Keys.Up ? -1 : 1);
        else if (key is Keys.PageUp or Keys.PageDown) Scroll(key == Keys.PageUp ? -Visible : Visible);
        else base.receiveKeyPress(key);
    }
    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        for (int i = 0; i < Tabs.Length; i++)
            if (Tab(i).Contains(x,y)) { Switch(i); return; }
        if (Previous.Contains(x,y)) { Scroll(-Visible); return; }
        if (Next.Contains(x,y)) { Scroll(Visible); return; }
        if (Special.Contains(x,y))
        {
            if (sleep != null)
            {
                exitThisMenu(false);
                Game1.currentLocation.answerDialogueAction(sleep, Array.Empty<string>());
            }
            else if (view == JournalView.Museum)
            {
                if (CollectionGuide.Museum.getRewardsForPlayer(Game1.player).Count > 0)
                    CollectionGuide.Museum.OpenRewardMenu();
                else message = "Gunther has no unclaimed rewards yet.";
            }
            return;
        }
        for (int i = 0; i < Visible && offset + i < page.Rows.Count; i++)
        {
            var row = page.Rows[offset + i];
            if (!ActionBox(Line(i)).Contains(x,y)) continue;
            if (row.Donation != null)
            {
                message = CollectionGuide.Donate(mod, row.Donation) ? $"Donated {row.Icon!.DisplayName}. See F6 Activity for the receipt." : "This exhibit or its supply changed.";
                Refresh(); Game1.playSound("smallSelect"); return;
            }
            if (row.Sale != null && row.Quantity > 0)
            {
                int moved = mod.Journal.Ship(view, row.Sale, row.Quantity);
                message = $"Queued {moved} {row.Sale.Name} for {moved * (long)row.Sale.UnitPrice:N0}g. V can undo before bed.";
                Refresh(); if (moved > 0) Game1.playSound("Ship");
                return;
            }
        }
        base.receiveLeftClick(x,y,playSound);
    }
    private static void Text(SpriteBatch b, string text, int x, int y, int available, Color color, float scale)
    {
        float w = Game1.smallFont.MeasureString(text).X;
        if (w > 0) scale = Math.Min(scale, Math.Max(1, available) / w);
        b.DrawString(Game1.smallFont, text, new Vector2(x,y), color, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
    }
    private static void Button(SpriteBatch b, Rectangle rect, string text, bool accent = false)
    {
        b.Draw(Game1.staminaRect,rect,accent ? Leaf : Stripe);
        Text(b,text,rect.X+8,rect.Y+7,rect.Width-16,Color.White,.79f);
    }
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.staminaRect, new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height), Color.Black * .62f);
        b.Draw(Game1.staminaRect, new Rectangle(xPositionOnScreen,Y,width,height), Panel);
        Text(b, sleep == null ? "Gunther's desk & farm journal" : "Before you turn in", X+2,Y+13,Inner-72,Color.LightGoldenrodYellow,1.12f);
        for (int i = 0; i < Tabs.Length; i++) Button(b,Tab(i),Tabs[i],(int)view == i);
        Text(b,page.Summary,X+4,Y+100,Inner-8,Color.PaleGoldenrod,.86f);
        if (page.Rows.Count == 0)
        {
            string hint = view == JournalView.Cavern ? "Your next Skull Cavern pickups will appear here, even after you put them away." :
                view == JournalView.Today ? "Pick something up or collect a machine product to start today's haul. Stock shows what you already own." : "No entries to show.";
            Text(b,hint,X+6,Y+142,Inner-12,Color.White,.85f);
        }
        for (int i = 0; i < Visible && offset+i < page.Rows.Count; i++)
        {
            var r = Line(i); var row = page.Rows[offset+i]; b.Draw(Game1.staminaRect,r,i%2==0 ? Stripe : new Color(34,54,47));
            int tx = r.X+9;
            if (row.Icon != null)
            {
                row.Icon.drawInMenu(b,new Vector2(r.X+7,r.Y+13),.72f,1,.9f,StackDrawType.Hide);
                tx += 57;
            }
            bool action = row.Donation != null || row.Quantity > 0;
            int space = (action ? ActionBox(r).Left : r.Right) - tx - 8;
            Text(b,row.Title,tx,r.Y+6,space,Color.White,.88f);
            var detail = Game1.parseText(row.Detail,Game1.smallFont,Math.Max(90,(int)(space/.76f))).Split('\n');
            for (int j = 0; j < Math.Min(2,detail.Length); j++)
                Text(b,j == 1 ? string.Join(" ", detail.Skip(1)) : detail[j],tx,r.Y+30+19*j,space,Color.LightGray,.76f);
            if (action) Button(b,ActionBox(r),row.Donation != null ? "Donate 1" : $"Ship {row.Quantity}",true);
        }
        Button(b,Previous,"Prev"); Button(b,Next,"Next");
        bool special = sleep != null || view == JournalView.Museum;
        if (special) Button(b,Special,sleep != null ? "Go to sleep" : "Gunther's rewards",true);
        string status = message.Length > 0 ? message : $"{(page.Rows.Count == 0 ? 0 : offset+1)}-{Math.Min(page.Rows.Count,offset+Visible)} of {page.Rows.Count}   |   Wheel to scroll. Esc to close.";
        Text(b,status,Next.Right+10,Previous.Y+7,(special ? Special.Left : X+Inner)-Next.Right-17,Color.PaleGoldenrod,.74f);
        base.draw(b); drawMouse(b);
    }
}
