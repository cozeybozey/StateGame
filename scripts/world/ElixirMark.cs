using Godot;

// The cell that the Elixir of Strength marks: a unit placed on it starts the battle stronger
public partial class ElixirMark : Node2D
{
  private static readonly Color MarkColor = new Color("7be36b");

  public int Amount = 0;

  public override void _Ready()
  {
    // Above units, so the mark stays visible when one stands on it
    ZIndex = 15;
  }

  public override void _Draw()
  {
    Rect2 cell = new Rect2(-Vector2.One * GlobalConstants.TileSize / 2, Vector2.One * GlobalConstants.TileSize);
    DrawRect(cell, new Color(MarkColor, 0.35f));
    DrawRect(cell.Grow(-1), MarkColor, false, 2);

    Vector2 badge = new Vector2(16, 12);
    Vector2 corner = cell.End - badge;
    DrawRect(new Rect2(corner, badge), MarkColor);
    DrawString(ThemeDB.FallbackFont, corner + new Vector2(0, 10), $"+{Amount}", HorizontalAlignment.Center, badge.X, 11, Colors.Black);
  }
}
