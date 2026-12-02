namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when VGAGRAPH/VGAHEAD/VGADICT data is malformed
/// (bad offsets, truncated chunks, or invalid picture/font structures).
/// </summary>
public class VgagraphFormatException : Exception
{
    public VgagraphFormatException(string message) : base(message) { }
}
