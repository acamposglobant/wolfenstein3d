namespace Wolf3D.Assets;

/// <summary>
/// A fully decompressed Wolfenstein 3D level: three 64×64 tile planes.
/// </summary>
/// <remarks>
/// Plane semantics follow the original engine (WL_DEF.H / WL_GAME.C):
/// <list type="bullet">
///   <item><b>Plane 0</b> — walls, doors, elevator/exit tiles.</item>
///   <item><b>Plane 1</b> — actors, objects, pickups, and the player spawn
///   tile (19 = north-facing spawn in registered WL6).</item>
///   <item><b>Plane 2</b> — floor markers (area codes, ambush tiles, etc.),
///   used by the original for the <c>areaconnect</c>/sound propagation data.</item>
/// </list>
/// </remarks>
public sealed class LevelMap
{
    /// <summary>Level index within the campaign (0-based).</summary>
    public int Index { get; }

    /// <summary>Map name from the 16-byte null-terminated ASCII field.</summary>
    public string Name { get; }

    /// <summary>Map width in tiles (always 64 for retail Wolf3D).</summary>
    public int Width { get; }

    /// <summary>Map height in tiles (always 64 for retail Wolf3D).</summary>
    public int Height { get; }

    /// <summary>Plane 0 — walls, doors, exit/elevator tiles.</summary>
    public ushort[] WallPlane { get; }

    /// <summary>Plane 1 — actors, objects, pickups, player spawn.</summary>
    public ushort[] ObjectPlane { get; }

    /// <summary>Plane 2 — floor markers (area codes, ambush tiles).</summary>
    public ushort[] OtherPlane { get; }

    public LevelMap(int index, string name, ushort[] wallPlane, ushort[] objectPlane, ushort[] otherPlane)
    {
        if (wallPlane.Length != objectPlane.Length || wallPlane.Length != otherPlane.Length)
            throw new ArgumentException("All three planes must have identical lengths.");

        Index = index;
        Name = name;
        Width = (int)Math.Sqrt(wallPlane.Length);
        Height = wallPlane.Length / Width;
        WallPlane = wallPlane;
        ObjectPlane = objectPlane;
        OtherPlane = otherPlane;
    }

    /// <summary>Gets the wall tile at (x, y) with bounds checking.</summary>
    public ushort GetWall(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"Tile ({x}, {y}) outside {Width}×{Height} map.");
        return WallPlane[y * Width + x];
    }

    /// <summary>Gets the object/actor tile at (x, y) with bounds checking.</summary>
    public ushort GetObject(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"Tile ({x}, {y}) outside {Width}×{Height} map.");
        return ObjectPlane[y * Width + x];
    }

    /// <summary>Gets the floor/other tile at (x, y) with bounds checking.</summary>
    public ushort GetOther(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"Tile ({x}, {y}) outside {Width}×{Height} map.");
        return OtherPlane[y * Width + x];
    }

    /// <summary>True if (x, y) is inside the map bounds.</summary>
    public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;
}
