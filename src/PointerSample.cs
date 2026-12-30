using System.Numerics;
namespace DoroCursor;

internal readonly record struct PointerSample(Vector2 Position, Rectangle Bounds, double Time, bool Left,
    bool Right = false, bool Visible = true, bool OtherButton=false);
