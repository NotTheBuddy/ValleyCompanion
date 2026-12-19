using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyCompanion;

internal sealed class CompanionMenu : IClickableMenu
{
    private readonly ModEntry mod;
    private readonly string[] tabs = { "Today", "People", "Bundles", "Storage", "Activity", "Fishing", "Help" };
    private List<string> lines = new();
    private int tab, offset;
    private const int LineHeight = 30;
    private int VisibleLines => Math.Max(1, (height - 190) / LineHeight);
    private Rectangle SettingsButton => new(xPositionOnScreen + width - 142, yPositionOnScreen + 20, 110, 38);
    private Rectangle JournalButton => new(SettingsButton.X - 116, SettingsButton.Y, 108, 38);

    public CompanionMenu(ModEntry mod) : base(0, 0, 0, 0, true)
    {
        this.mod = mod;
        Resize();
        Refresh();
    }

    private void Resize()
    {
        width = Math.Min(1100, Game1.uiViewport.Width - 48);
        height = Math.Min(800, Game1.uiViewport.Height - 48);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        initializeUpperRightCloseButton();
        if (lines.Count > 0) Refresh();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => Resize();

    private void Refresh()
    {
        try
        {
            List<string> raw = tab switch
            {
                0 => Reports.Today(mod.Config), 1 => Reports.People(), 2 => Reports.Bundles(),
                3 => mod.Shared.Report(mod.Config),
                4 => Reports.Activity(), 5 => Reports.Fishing(), _ => Reports.Help(mod.Config)
            };
            lines = raw.SelectMany(line => Game1.parseText(line, Game1.smallFont, width - 64).Split('\n')).ToList();
        }
        catch (Exception ex)
        {
            lines = new() { "This report could not be read. Other pack features remain available.", ex.Message };
            mod.Monitor.Log($"Report error: {ex}", StardewModdingAPI.LogLevel.Warn);
        }
        offset = Math.Clamp(offset, 0, Math.Max(0, lines.Count - VisibleLines));
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (SettingsButton.Contains(x, y)) { mod.OpenSettings(); return; }
        if (mod.Journal.Enabled && JournalButton.Contains(x, y)) { mod.Journal.Open(JournalView.Today); return; }
        for (int i = 0; i < tabs.Length; i++)
        {
            if (new Rectangle(xPositionOnScreen + 24 + i * (width - 48) / tabs.Length, yPositionOnScreen + 72, (width - 48) / tabs.Length, 42).Contains(x, y))
            {
                tab = i; offset = 0; Refresh(); Game1.playSound("smallSelect"); return;
            }
        }
        base.receiveLeftClick(x, y, playSound);
    }

    public override void receiveScrollWheelAction(int direction) =>
        offset = Math.Clamp(offset + (direction > 0 ? -3 : 3), 0, Math.Max(0, lines.Count - VisibleLines));

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Down || key == Keys.PageDown)
            offset = Math.Min(Math.Max(0, lines.Count - VisibleLines), offset + (key == Keys.Down ? 1 : VisibleLines));
        else if (key == Keys.Up || key == Keys.PageUp)
            offset = Math.Max(0, offset - (key == Keys.Up ? 1 : VisibleLines));
        else if (key == Keys.Left || key == Keys.Right)
        {
            tab = (tab + (key == Keys.Left ? tabs.Length - 1 : 1)) % tabs.Length; offset = 0; Refresh();
        }
        else base.receiveKeyPress(key);
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.staminaRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * .5f);
        b.Draw(Game1.staminaRect, new Rectangle(xPositionOnScreen, yPositionOnScreen, width, height), new Color(24, 42, 34));
        b.DrawString(Game1.dialogueFont, "Valley Companion", new Vector2(xPositionOnScreen + 24, yPositionOnScreen + 20), Color.LightGoldenrodYellow);
        b.Draw(Game1.staminaRect, SettingsButton, new Color(63, 85, 64));
        b.DrawString(Game1.smallFont, "Settings", new Vector2(SettingsButton.X + 12, SettingsButton.Y + 8), Color.White);
        if (mod.Journal.Enabled)
        {
            b.Draw(Game1.staminaRect, JournalButton, new Color(63, 85, 64));
            b.DrawString(Game1.smallFont, "Journal", new Vector2(JournalButton.X + 12, JournalButton.Y + 8), Color.White);
        }
        for (int i = 0; i < tabs.Length; i++)
        {
            int tx = xPositionOnScreen + 24 + i * (width - 48) / tabs.Length;
            b.Draw(Game1.staminaRect, new Rectangle(tx, yPositionOnScreen + 72, (width - 48) / tabs.Length - 4, 42),
                i == tab ? new Color(103, 110, 60) : new Color(43, 65, 52));
            b.DrawString(Game1.smallFont, tabs[i], new Vector2(tx + 12, yPositionOnScreen + 82), Color.White);
        }
        for (int i = 0; i < VisibleLines && i + offset < lines.Count; i++)
            b.DrawString(Game1.smallFont, lines[i + offset], new Vector2(xPositionOnScreen + 28, yPositionOnScreen + 132 + i * LineHeight), Color.White);
        b.DrawString(Game1.smallFont, $"Scroll / Up / Down: read   Left / Right: tabs   Esc: close     {offset + 1}-{Math.Min(lines.Count, offset + VisibleLines)} / {lines.Count}",
            new Vector2(xPositionOnScreen + 24, yPositionOnScreen + height - 40), Color.LightGoldenrodYellow, 0, Vector2.Zero, .8f, SpriteEffects.None, 1);
        base.draw(b);
        drawMouse(b);
    }
}
