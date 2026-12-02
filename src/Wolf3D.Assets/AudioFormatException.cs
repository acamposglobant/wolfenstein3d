namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when AUDIOHED/AUDIOT data is malformed
/// (bad offsets, truncated chunks, or invalid sound structures).
/// </summary>
public class AudioFormatException : Exception
{
    public AudioFormatException(string message) : base(message) { }
}
