using System.Buffers.Binary;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Pins audio enum boundary constants against WOLFSRC/AUDIOWL6.H.
/// </summary>
public class AudioEnumsTests
{
    [Fact]
    public void SoundName_Boundaries_MatchAudiotWl6Header()
    {
        Assert.Equal(0, (int)SoundName.HitWall);
        Assert.Equal(1, (int)SoundName.SelectWpn);
        Assert.Equal(2, (int)SoundName.SelectItem);
        Assert.Equal(3, (int)SoundName.Heartbeat);
        Assert.Equal(9, (int)SoundName.PlayerDeath);
        Assert.Equal(11, (int)SoundName.AtkGatling);
        Assert.Equal(21, (int)SoundName.Halt);
        Assert.Equal(22, (int)SoundName.DeathScream2);
        Assert.Equal(29, (int)SoundName.DeathScream1);
        Assert.Equal(38, (int)SoundName.GetGatling);
        Assert.Equal(46, (int)SoundName.PushWall);
        Assert.Equal(49, (int)SoundName.BossActive);
        Assert.Equal(62, (int)SoundName.TotHund);
        Assert.Equal(65, (int)SoundName.HitlerHa);
        Assert.Equal(69, (int)SoundName.Flamethrower);
        Assert.Equal(79, (int)SoundName.Donner);
        Assert.Equal(84, (int)SoundName.Roses);
        Assert.Equal(85, (int)SoundName.MissileFire);
        Assert.Equal(86, (int)SoundName.MissileHit);
        Assert.Equal(87, (int)SoundName.LastSound);
    }

    [Fact]
    public void SoundName_AllValuesUnique()
    {
        var values = Enum.GetValues<SoundName>().Select(v => (int)v).ToArray();
        Assert.Equal(values.Length, values.Distinct().Count());
    }

    [Fact]
    public void MusicTrack_Boundaries_MatchAudiotWl6Header()
    {
        Assert.Equal(0, (int)MusicTrack.Corner);
        Assert.Equal(1, (int)MusicTrack.Dungeon);
        Assert.Equal(2, (int)MusicTrack.WarMarch);
        Assert.Equal(6, (int)MusicTrack.IntroCw3);
        Assert.Equal(7, (int)MusicTrack.NaziNor);
        Assert.Equal(14, (int)MusicTrack.Wonderin);
        Assert.Equal(19, (int)MusicTrack.Ultimate);
        Assert.Equal(20, (int)MusicTrack.NaziRap);
        Assert.Equal(21, (int)MusicTrack.ZeroHour);
        Assert.Equal(23, (int)MusicTrack.Roster);
        Assert.Equal(26, (int)MusicTrack.PacMan);
        Assert.Equal(27, (int)MusicTrack.LastMusic);
    }

    [Fact]
    public void AudioEnums_BankOffsets_MatchAudiotWl6Header()
    {
        Assert.Equal(87, AudioEnums.NumSounds);
        Assert.Equal(288, AudioEnums.NumSndChunks);
        Assert.Equal(0, AudioEnums.StartPcSounds);
        Assert.Equal(87, AudioEnums.StartAdLibSounds);
        Assert.Equal(174, AudioEnums.StartDigiSounds);
        Assert.Equal(261, AudioEnums.StartMusic);
        Assert.Equal(27, AudioEnums.LastMusic);
    }

    [Fact]
    public void AudioEnums_BankLayout_IsConsistent()
    {
        // 3 banks of 87 + 27 music = 288 total chunks
        Assert.Equal(AudioEnums.NumSndChunks,
            AudioEnums.StartMusic + AudioEnums.LastMusic);
        Assert.Equal(AudioEnums.NumSounds, SoundName.LastSound - SoundName.HitWall);
        Assert.Equal(AudioEnums.LastMusic, (int)MusicTrack.LastMusic);
    }

    [Fact]
    public void AudioArchive_StronglyTypedLookups_Work()
    {
        // Build a minimal synthetic archive and verify enum-based access
        var pcChunk = new byte[6 + 2];
        BinaryPrimitives.WriteInt32LittleEndian(pcChunk.AsSpan(0, 4), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(pcChunk.AsSpan(4, 2), 50);
        pcChunk[6] = 0x40;
        pcChunk[7] = 0x30;

        var chunks = new List<byte[]>();
        for (int i = 0; i < AudioEnums.NumSounds; i++)
            chunks.Add(pcChunk);
        for (int i = 0; i < AudioEnums.NumSounds; i++)
            chunks.Add(new byte[23]); // AdLib stubs
        for (int i = 0; i < AudioEnums.NumSounds; i++)
            chunks.Add(new byte[6]); // digi stubs
        chunks.Add(new byte[4]); // IMF: one command

        var head = new byte[(chunks.Count + 1) * 4];
        int offset = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(i * 4, 4), offset);
            offset += chunks[i].Length;
        }
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(chunks.Count * 4, 4), offset);
        var audiot = new byte[offset];
        int pos = 0;
        foreach (var chunk in chunks)
        {
            chunk.CopyTo(audiot, pos);
            pos += chunk.Length;
        }

        var archive = AudioArchive.Load(head, audiot);

        var pc = archive.GetPcSound(SoundName.HitWall);
        Assert.Equal(2, pc.Length);
        Assert.Equal(50, pc.Priority);

        var music = archive.GetMusic(MusicTrack.Corner);
        Assert.Single(music.Commands);
    }
}
