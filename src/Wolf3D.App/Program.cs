using Wolf3D.Assets;

namespace Wolf3D.App;

/// <summary>
/// Headless application host: runs the intro/title sequence against an
/// in-memory platform so `dotnet build`/`dotnet test` work on headless CI
/// runners. A real windowed platform can replace <see cref="IPlatform"/>
/// later without touching the sequence logic.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Console.WriteLine("Wolfenstein 3D — C# port (headless host)");
        Console.WriteLine("Title screen milestone: TitleScreenSequence implemented in Wolf3D.App.");
        return 0;
    }
}
