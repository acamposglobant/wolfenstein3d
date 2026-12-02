namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when MAPHEAD/GAMEMAPS data is malformed
/// (bad signature, corrupt offsets, or truncated data).
/// </summary>
public class MapFormatException : Exception
{
    public MapFormatException(string message) : base(message) { }
}
