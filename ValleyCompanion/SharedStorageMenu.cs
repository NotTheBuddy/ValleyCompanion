using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyCompanion;

internal sealed class SharedStorageMenu : IClickableMenu
{
    private readonly SharedStorage storage;
    private readonly bool allowChanges;
    private readonly string[] categories = { "All", "Materials", "Crops & Forage", "Fishing", "Food", "Animal & Artisan", "Seeds & Garden", "Gear & Misc" };
    private List<SharedStorage.Container> containers;
    private List<SharedStorage.Group> groups = new();
    private readonly TextBox search;
    private string previousSearch = "", category = "All", status = "Shift-click storage to equip. Click storage to take items or your backpack to deposit.";
    private int sortMode;
    private static readonly string[] SortLabels = { "Category", "Name", "Quantity" };
    private Rectangle OrganizeButton => new(xPositionOnScreen + 18, yPositionOnScreen + 70, 176, 38);
    private Rectangle SortButton => new(search.X + search.Width + 12, search.Y + 5, 202, 38);
    private int page, cell, columns = 12, rows, gridX, gridY, bagY;
    private Item? hoverItem;
    private string hoverText = "";
    internal bool IsSearching => search.Selected;
    private int PageSize => columns * rows;
    private int PageCount => Math.Max(1, (groups.Count + PageSize - 1) / PageSize);
    private Rectangle QuickButton => new(xPositionOnScreen + width - 204, yPositionOnScreen + 22, 166, 38);
    private Rectangle PreviousButton => new(gridX, bagY - 51, 70, 34);
    private Rectangle NextButton => new(gridX + 228, bagY - 51, 70, 34);
    private Rectangle CategoryButton(int i) => new(xPositionOnScreen + 18, gridY + i * 43, 176, 38);
    private Rectangle GridSlot(int i) => new(gridX + i % columns * cell, gridY + i / columns * cell, cell - 3, cell - 3);
    private Rectangle BagSlot(int i) => new(gridX + i % 12 * cell, bagY + i / 12 * cell, cell - 3, cell - 3);

    internal SharedStorageMenu(SharedStorage storage, bool allowChanges) : base(0, 0, 0, 0, true)
    {
        this.storage = storage;
        this.allowChanges = allowChanges;
        if (!allowChanges)
            status = "Browse only. Hover an item to find its chest. Enable conveniences in settings to move items.";
        containers = storage.FindChests();
        search = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor);
        search.OnEnterPressed += _ => { search.Selected = false; Rebuild(); };
        Resize();
        Rebuild();
    }

    private void Resize()
    {
        width = Math.Min(1180, Game1.uiViewport.Width - 32);
        height = Math.Min(900, Game1.uiViewport.Height - 32);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        cell = Math.Min(64, Math.Max(38, (width - 236) / 12));
        gridX = xPositionOnScreen + 212;
        gridY = yPositionOnScreen + 130;
        bagY = yPositionOnScreen + height - cell * 3 - 58;
        rows = Math.Max(1, (bagY - gridY - 54) / cell);
        search.X = gridX; search.Y = yPositionOnScreen + 68; search.Width = Math.Min(470, width - 440);
        initializeUpperRightCloseButton();
        page = Math.Min(page, PageCount - 1);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => Resize();
    private void Rebuild()
    {
        groups = SharedStorage.GroupItems(containers, category, search.Text);
        if (sortMode == 1) groups = groups.OrderBy(g => g.Sample.DisplayName).ThenByDescending(g => g.Sample.Quality).ToList();
        if (sortMode == 2) groups = groups.OrderByDescending(g => g.Count).ThenBy(g => g.Sample.DisplayName).ToList();
        previousSearch = search.Text;
        page = Math.Clamp(page, 0, PageCount - 1);
    }
    public override void update(GameTime time)
    {
        base.update(time);
        if (search.Text != previousSearch) { page = 0; Rebuild(); }
    }

    private bool Transfer(int x, int y, bool one)
    {
        if (!allowChanges) return false;
        for (int i = 0; i < PageSize && page * PageSize + i < groups.Count; i++)
            if (GridSlot(i).Contains(x, y))
            {
                var group = groups[page * PageSize + i];
                string name = group.Sample.DisplayName;
                if (!one && (Game1.oldKBState.IsKeyDown(Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Keys.RightShift)))
                {
                    status = SharedStorage.Equip(group, Game1.player) ? $"Equipped {name} in your selected slot." : "That stack is unavailable.";
                    Rebuild();
                    return true;
                }
                int moved = SharedStorage.Withdraw(group, Game1.player, one);
                status = moved > 0 ? $"Took {moved} {name}." : "Your backpack is full.";
                if (moved > 0) Game1.playSound("coin");
                Rebuild(); return true;
            }
        for (int i = 0; i < Game1.player.MaxItems && i < 36; i++)
            if (BagSlot(i).Contains(x, y) && Game1.player.Items.ElementAtOrDefault(i) is Item item)
            {
                string name = item.DisplayName;
                int moved = SharedStorage.Deposit(containers, Game1.player, i, one);
                status = moved > 0 ? $"Stored {moved} {name}." : "Linked chests are full. Add another chest for more space.";
                if (moved > 0) Game1.playSound("Ship");
                Rebuild(); return true;
            }
        return false;
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        search.Selected = new Rectangle(search.X, search.Y, search.Width, 48).Contains(x, y);
        if (search.Selected) { Game1.keyboardDispatcher.Subscriber = search; return; }
        for (int i = 0; i < categories.Length; i++)
            if (CategoryButton(i).Contains(x, y)) { category = categories[i]; page = 0; Rebuild(); return; }
        if (allowChanges && OrganizeButton.Contains(x, y))
        {
            int moved = storage.Organizer?.Invoke() ?? 0;
            containers = storage.FindChests();
            Rebuild();
            status = $"Organized chests. Moved {moved} items between shelves.";
            return;
        }
        if (SortButton.Contains(x, y))
        {
            sortMode = (sortMode + 1) % SortLabels.Length;
            page = 0;
            Rebuild();
            return;
        }
        if (allowChanges && QuickButton.Contains(x, y))
        {
            int moved = SharedStorage.QuickStack(containers, Game1.player);
            status = $"Quick stacked {moved} items. Hotbar, tools and quest items stay with you.";
            Rebuild(); return;
        }
        if (PreviousButton.Contains(x, y)) { page = Math.Max(0, page - 1); return; }
        if (NextButton.Contains(x, y)) { page = Math.Min(PageCount - 1, page + 1); return; }
        if (!Transfer(x, y, false)) base.receiveLeftClick(x, y, playSound);
    }
    public override void receiveRightClick(int x, int y, bool playSound = true) => Transfer(x, y, true);
    public override void receiveScrollWheelAction(int direction)
    {
        if (!search.Selected) page = Math.Clamp(page + (direction > 0 ? -1 : 1), 0, PageCount - 1);
    }
    public override void receiveKeyPress(Keys key)
    {
        if (search.Selected)
        {
            if (key is Keys.Escape or Keys.Enter) search.Selected = false;
            return;
        }
        if (key is Keys.PageDown or Keys.Right) page = Math.Min(PageCount - 1, page + 1);
        else if (key is Keys.PageUp or Keys.Left) page = Math.Max(0, page - 1);
        else base.receiveKeyPress(key);
    }
    protected override void cleanupBeforeExit()
    {
        search.Selected = false;
        if (Game1.keyboardDispatcher.Subscriber == search) Game1.keyboardDispatcher.Subscriber = null;
        base.cleanupBeforeExit();
    }
    public override void performHoverAction(int x, int y)
    {
        hoverItem = null; hoverText = "";
        if (allowChanges && QuickButton.Contains(x, y)) hoverText = "Store matching backpack stacks. Keeps hotbar, tools, equipment and quest items.";
        for (int i = 0; i < PageSize && page * PageSize + i < groups.Count; i++)
            if (GridSlot(i).Contains(x, y))
            {
                var group = groups[page * PageSize + i];
                hoverItem = group.Sample;
                hoverText = $"{group.Sample.DisplayName} x{group.Count}\n" + string.Join(", ", group.Parts.Select(p => SharedStorage.ChestLabel(p.Container)).Distinct());
            }
        for (int i = 0; i < Math.Min(36, Game1.player.MaxItems); i++)
            if (BagSlot(i).Contains(x, y)) hoverItem = Game1.player.Items.ElementAtOrDefault(i);
    }

    private static void Label(SpriteBatch b, string text, int x, int y, Color color, float scale = 1) =>
        b.DrawString(Game1.smallFont, text, new Vector2(x, y), color, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
    private static void Panel(SpriteBatch b, Rectangle rect, Color color) => b.Draw(Game1.staminaRect, rect, color);
    private void DrawItem(SpriteBatch b, Item item, Rectangle rect, int? count = null)
    {
        item.drawInMenu(b, new Vector2(rect.X, rect.Y), cell / 64f, 1, .9f,
            count.HasValue ? StackDrawType.HideButShowQuality : StackDrawType.Draw, Color.White, true);
        if (count.HasValue)
        {
            string text = count.Value.ToString();
            float scale = .72f;
            Vector2 size = Game1.smallFont.MeasureString(text) * scale;
            Vector2 at = new(rect.Right - size.X - 2, rect.Bottom - size.Y - 1);
            b.DrawString(Game1.smallFont, text, at + Vector2.One, Color.Black, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
            b.DrawString(Game1.smallFont, text, at, Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
        }
    }
    public override void draw(SpriteBatch b)
    {
        Panel(b, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * .6f);
        Panel(b, new Rectangle(xPositionOnScreen, yPositionOnScreen, width, height), new Color(24, 42, 34));
        b.DrawString(Game1.dialogueFont, "Shared Storage", new Vector2(xPositionOnScreen + 24, yPositionOnScreen + 20), Color.LightGoldenrodYellow);
        Label(b, $"{containers.Count} chests | {containers.Sum(c => c.Chest.Items.Count(i => i != null))}/{containers.Sum(c => c.Chest.GetActualCapacity())} slots", xPositionOnScreen + 310, yPositionOnScreen + 30, Color.White, .85f);
        if (allowChanges)
        {
            Panel(b, QuickButton, new Color(82, 105, 61)); Label(b, "Quick stack", QuickButton.X + 12, QuickButton.Y + 8, Color.White);
            Panel(b, OrganizeButton, new Color(63,85,64)); Label(b, "Organize chests", OrganizeButton.X+8, OrganizeButton.Y+8, Color.White,.8f);
        }
        else Label(b, "BROWSE ONLY", OrganizeButton.X + 8, OrganizeButton.Y + 8, Color.LightGoldenrodYellow, .8f);
        search.Draw(b);
        if (string.IsNullOrWhiteSpace(search.Text) && !search.Selected) Label(b, "Search items...", search.X + 12, search.Y + 11, Color.Gray, .9f);
        Panel(b, SortButton, new Color(63,85,64)); Label(b, "Sort: " + SortLabels[sortMode], SortButton.X+8, SortButton.Y+8, Color.White,.8f);
        for (int i = 0; i < categories.Length; i++)
        {
            Rectangle rect = CategoryButton(i);
            Panel(b, rect, categories[i] == category ? new Color(109, 110, 60) : new Color(43, 66, 52));
            Label(b, categories[i], rect.X + 9, rect.Y + 9, Color.White, .82f);
        }
        for (int i = 0; i < PageSize; i++)
        {
            Rectangle rect = GridSlot(i); Panel(b, rect, new Color(60, 79, 62));
            if (page * PageSize + i < groups.Count)
            {
                var group = groups[page * PageSize + i]; DrawItem(b, group.Sample, rect, group.Count);
            }
        }
        if (groups.Count == 0) Label(b, "No matching stored items.", gridX + 12, gridY + 18, Color.White);
        Panel(b, PreviousButton, new Color(63, 85, 64)); Label(b, "<", PreviousButton.X + 25, PreviousButton.Y + 5, Color.White);
        Label(b, $"Page {page + 1} / {PageCount}", gridX + 82, bagY - 46, Color.White, .9f);
        Panel(b, NextButton, new Color(63, 85, 64)); Label(b, ">", NextButton.X + 25, NextButton.Y + 5, Color.White);
        Label(b, allowChanges ? "YOUR BACKPACK - click to store" : "YOUR BACKPACK", gridX + 328, bagY - 40, Color.LightGoldenrodYellow, .8f);
        for (int i = 0; i < 36; i++)
        {
            Rectangle rect = BagSlot(i);
            Panel(b, rect, i >= Game1.player.MaxItems ? new Color(30, 43, 36) : new Color(73, 79, 60));
            if (i < Game1.player.MaxItems && Game1.player.Items.ElementAtOrDefault(i) is Item item) DrawItem(b, item, rect);
        }
        Label(b, status, xPositionOnScreen + 24, yPositionOnScreen + height - 34, Color.LightGoldenrodYellow, .76f);
        base.draw(b);
        if (hoverItem != null)
            IClickableMenu.drawToolTip(b, hoverItem.getDescription(), string.IsNullOrEmpty(hoverText) ? hoverItem.DisplayName : hoverText, hoverItem);
        else if (hoverText.Length > 0) IClickableMenu.drawHoverText(b, Game1.parseText(hoverText, Game1.smallFont, 420), Game1.smallFont);
        drawMouse(b);
    }
}
