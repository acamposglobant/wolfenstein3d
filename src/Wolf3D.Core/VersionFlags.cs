namespace Wolf3D.Core;

/// <summary>
/// Audit of the original build configuration in <c>WOLFSRC/VERSION.H</c>
/// (id Software Wolfenstein 3D source release, September 1992).
/// </summary>
/// <remarks>
/// <para>
/// The legacy <c>VERSION.H</c> selects the retail variant of the game via
/// preprocessor flags. The audited, as-shipped configuration is:
/// </para>
/// <list type="bullet">
///   <item><c>GOODTIMES</c> — <b>defined</b>: registered Wolfenstein 3D build
///   (published by FormGen / GT Interactive), i.e. the <c>.WL6</c> asset set.
///   The shareware Apogee release (<c>UPLOAD</c>) and the Spear of Destiny
///   mission pack (<c>SPEAR</c>) are commented out.</item>
///   <item><c>ARTSEXTERN</c> — <b>defined</b>: graphics lumps are loaded from
///   external <c>VGADICT/VGAHEAD/VGAGRAPH</c> files rather than linked in.</item>
///   <item><c>DEMOSEXTERN</c> — <b>defined</b>: demo lumps (<c>DEMO0-3</c>)
///   are loaded from external files.</item>
///   <item><c>CARMACIZED</c> — <b>defined</b>: map lumps use Carmack
///   compression (see <c>ID_CA.C</c>); the C# port must implement the
///   Carmack decompressor (task W3D-005).</item>
///   <item><c>JAPAN</c>, <c>MYPROFILE</c>, <c>DEBCHECK</c>, <c>UPLOAD</c> —
///   <b>not defined</b> in the audited build.</item>
/// </list>
/// <para>
/// <b>Migration decision (W3D-003):</b> the C# port targets the
/// <b>registered Wolfenstein 3D (<c>.WL6</c>, <c>GOODTIMES</c>)</b> asset set.
/// Spear of Destiny (<c>.SOD</c>) support is out of scope for the initial
/// migration; the flags below are encoded as runtime constants so asset
/// loaders can branch without recompilation.
/// </para>
/// </remarks>
public static class VersionFlags
{
    /// <summary>Release year from WL_DEF.H (<c>YEAR 1992</c>).</summary>
    public const int Year = 1992;

    /// <summary>Release month from WL_DEF.H (<c>MONTH 9</c>).</summary>
    public const int Month = 9;

    /// <summary>Release day from WL_DEF.H (<c>DAY 30</c>).</summary>
    public const int Day = 30;

    /// <summary>
    /// Registered Wolfenstein 3D build (<c>GOODTIMES</c> defined in VERSION.H).
    /// When false, the engine targets the shareware <c>.WL1</c> upload.
    /// </summary>
    public const bool GoodTimes = true;

    /// <summary>
    /// Spear of Destiny build (<c>SPEAR</c> commented out in VERSION.H).
    /// The migration targets registered Wolf3D, so this is false.
    /// </summary>
    public const bool Spear = false;

    /// <summary>
    /// Japanese localization build (<c>JAPAN</c> commented out in VERSION.H).
    /// </summary>
    public const bool Japan = false;

    /// <summary>
    /// Shareware upload build (<c>UPLOAD</c> commented out in VERSION.H).
    /// When true the engine loads <c>.WL1</c> instead of <c>.WL6</c>.
    /// </summary>
    public const bool Upload = false;

    /// <summary>
    /// External arts lumps (<c>ARTSEXTERN</c> defined): graphics load from
    /// VGADICT/VGAHEAD/VGAGRAPH files instead of being linked into the EXE.
    /// </summary>
    public const bool ArtsExtern = true;

    /// <summary>
    /// External demo lumps (<c>DEMOSEXTERN</c> defined): built-in demos
    /// DEMO0-3 load from the asset archives.
    /// </summary>
    public const bool DemosExtern = true;

    /// <summary>
    /// Carmack-compressed map lumps (<c>CARMACIZED</c> defined): GAMEMAPS
    /// chunks require Carmack decompression (W3D-005).
    /// </summary>
    public const bool Carmacized = true;

    /// <summary>Profiling instrumentation (<c>MYPROFILE</c> — not defined).</summary>
    public const bool MyProfile = false;

    /// <summary>Debug anti-piracy check (<c>DEBCHECK</c> — not defined).</summary>
    public const bool DebCheck = false;

    /// <summary>
    /// The game-data file extension the asset pipeline must load, derived
    /// from the audited flags: registered (<c>GOODTIMES</c>) → <c>.WL6</c>,
    /// shareware upload → <c>.WL1</c>.
    /// </summary>
    public const string GameDataExtension = "WL6";
}
