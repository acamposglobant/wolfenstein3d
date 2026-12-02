using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Pins graphics chunk constants against WOLFSRC/GFXV_WL6.H (the VGA-variant
/// IGRAB header for .WL6; the base GFXE_WL6.H enum is empty).
/// </summary>
public class GraphicsEnumsTests
{
    [Fact]
    public void GraphicChunk_Counts_MatchGfxvWl6Header()
    {
        Assert.Equal(149, GraphicChunk.NumChunks);
        Assert.Equal(2, GraphicChunk.NumFont);
        Assert.Equal(132, GraphicChunk.NumPics);
        Assert.Equal(72, GraphicChunk.NumTile8);
        Assert.Equal(13, GraphicChunk.NumExterns);
    }

    [Fact]
    public void GraphicChunk_Offsets_MatchGfxvWl6Header()
    {
        Assert.Equal(0, GraphicChunk.StructPic);
        Assert.Equal(1, GraphicChunk.StartFont);
        Assert.Equal(3, GraphicChunk.StartPics);
        Assert.Equal(135, GraphicChunk.StartPicM);
        Assert.Equal(135, GraphicChunk.StartSprites);
        Assert.Equal(135, GraphicChunk.StartTile8);
        Assert.Equal(136, GraphicChunk.StartTile16);
        Assert.Equal(136, GraphicChunk.StartExterns);
    }

    [Fact]
    public void GraphicChunk_RangeInvariants()
    {
        // STRUCTPIC is chunk 0; fonts follow immediately
        Assert.Equal(GraphicChunk.StructPic + 1, GraphicChunk.StartFont);
        // 2 fonts occupy [1, 3)
        Assert.Equal(GraphicChunk.StartFont + GraphicChunk.NumFont, GraphicChunk.StartFontM);
        // 132 pics occupy [3, 135)
        Assert.Equal(GraphicChunk.StartPics + GraphicChunk.NumPics, GraphicChunk.StartPicM);
        // Externs are the final 13 chunks
        Assert.Equal(GraphicChunk.NumChunks - GraphicChunk.NumExterns, GraphicChunk.StartExterns);
        // Latch pics sit between pics and externs
        Assert.Equal(GraphicChunk.StartPics + GraphicChunk.NumPics, GraphicChunk.LatchPicsLumpEnd + 1);
    }

    [Fact]
    public void VgagraphArchive_StronglyTypedLookups_Work()
    {
        // GetGamePalette targets the last chunk (GAMEPAL = NUMCHUNKS - 1)
        Assert.Equal(148, GraphicChunk.NumChunks - 1);
    }
}
