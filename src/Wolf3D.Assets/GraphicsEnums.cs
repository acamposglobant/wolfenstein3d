namespace Wolf3D.Assets;

/// <summary>
/// VGAGRAPH chunk indices and range constants for registered Wolfenstein 3D
/// (.WL6), from WOLFSRC/GFXV_WL6.H (the VGA-variant IGRAB header; the
/// base GFXE_WL6.H enum is empty and its TILE16 constants describe the
/// VSWAP wall/sprite pages, not VGAGRAPH chunks).
/// </summary>
public static class GraphicChunk
{
    /// <summary>Total VGAGRAPH chunk count (NUMCHUNKS).</summary>
    public const int NumChunks = 149;

    // ---- Amount of each data item ----
    public const int NumFont = 2;
    public const int NumFontM = 0;
    public const int NumPics = 132;
    public const int NumPicM = 0;
    public const int NumSprites = 0;
    public const int NumTile8 = 72;
    public const int NumTile8M = 0;
    public const int NumExterns = 13;

    // ---- File offsets for data items ----
    /// <summary>Chunk 0 = pictable STRUCTPIC lump.</summary>
    public const int StructPic = 0;

    public const int StartFont = 1;
    public const int StartFontM = 3;
    public const int StartPics = 3;
    public const int StartPicM = 135;
    public const int StartSprites = 135;
    public const int StartTile8 = 135;
    public const int StartTile8M = 136;
    public const int StartTile16 = 136;
    public const int StartTile16M = 136;
    public const int StartTile32 = 136;
    public const int StartTile32M = 136;
    public const int StartExterns = 136;

    // ---- LUMP ranges (GFXV_WL6.H:170-184) ----
    public const int TitleLumpStart = 10;
    public const int TitleLumpEnd = 42;
    public const int LevelEndLumpStart = 43;
    public const int LevelEndLumpEnd = 85;
    public const int LatchPicsLumpStart = 91;
    public const int LatchPicsLumpEnd = 134;

    // ---- Title screen pics (GFXV_WL6.H:96-97) ----
    /// <summary>TITLEPIC chunk index (GFXV_WL6.H:96).</summary>
    public const int TitlePic = 87;

    /// <summary>PG13PIC chunk index (GFXV_WL6.H:97).</summary>
    public const int Pg13Pic = 88;
}
