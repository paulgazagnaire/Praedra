using System;
using System.Linq;
using Godot;
using PraedraViewer.Battle;

namespace PraedraViewer;

/// <summary>
/// Every ship illustration on one screen, drawn by <see cref="ShipPortrait"/> exactly as the hover cards draw them, so a reviewer can
/// check them all at once. `-- --ship-portraits FILE.png hand|collective|fighters [W H]`. Screens only.
/// </summary>
public partial class ShipPortraitSheet : Control
{
    public string Group = "hand";
    public string ShotPath;
    public int CardW, CardH;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Look.PicTile, AnchorRight = 1, AnchorBottom = 1, MouseFilter = MouseFilterEnum.Ignore });
        var list = ShipModels.Entries.Where(e => !e.StandIn && (Group == "fighters" ? e.Kind == "fighter"
            : e.Kind == "capital" && string.Equals(e.Side, Group, StringComparison.OrdinalIgnoreCase))).ToList();
        var view = GetViewportRect().Size;
        int cols = list.Count <= 4 ? 2 : list.Count <= 9 ? 3 : 4;
        int rows = (list.Count + cols - 1) / cols;
        // the card's own shape (16:9), as large as fits
        int w = (int)Math.Min((view.X - 16 * (cols + 1)) / cols, ((view.Y - 16) / rows - 34) * 16 / 9), h = w * 9 / 16;
        if (CardW > 0) { w = CardW; h = CardH; cols = Math.Max(1, (int)(view.X - 16) / (w + 16)); } // a given card size, e.g. the Fleet window's 136 x 80
        for (int i = 0; i < list.Count; i++)
        {
            var at = new Vector2(16 + i % cols * (w + 16), 12 + i / cols * (h + 34));
            var pic = ShipPortrait.Rect(ShipPortrait.For(list[i].Class, new Vector2I(w, h)), new Vector2(w, h));
            pic.Position = at; pic.Size = new Vector2(w, h);
            AddChild(pic);
            var name = Look.Words(list[i].Class, 16, Look.Text);
            name.Position = at + new Vector2(0, h + 2);
            AddChild(name);
        }
        if (ShotPath != null)
            GetTree().CreateTimer(1.5).Timeout += () => { GetViewport().GetTexture().GetImage().SavePng(ShotPath); GD.Print("Saved screenshot " + ShotPath); GetTree().Quit(); };
    }
}
