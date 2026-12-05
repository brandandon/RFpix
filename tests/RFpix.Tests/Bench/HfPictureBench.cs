// HfPictureBench.cs - what RF-Hybrid's tests (HybridTests.cs) need of the HF picture bench: a test photo,
// and the sound a picture gives after an HF path (HfChannel) and noise. The bench itself, comparing RF-Hybrid
// with analog SSTV and HamDRM over many paths and pictures, is kept in RFpix-Fast; this gives exactly the same
// sound for the same path, level and seed, so the tests' numbers are the same in both.

using RFpix.Imaging;

namespace RFpix.Tests.Bench;

public static class HfPictureBench
{
    private const int Rate = 48000;

    /// <summary>The test photos, by name, 640 x 496: the astronaut (scikit-image's sample, a NASA photo).</summary>
    public static IReadOnlyList<(string Name, DecodedPicture Picture)> Pictures() =>
        new[] { "astronaut" }.Select(n => (n, Pictures_Load(n))).ToList();

    private static DecodedPicture Pictures_Load(string name) =>
        RFpix.Imaging.Pictures.Load(Path.Combine(Recordings.Folder, "..", "RFpix.Tests", "Bench", "Pictures", name + ".png"));

    /// <summary>A path's number, for its seeds: its place in HfCondition.All, or 5 for flat fading.</summary>
    public static int PathIndex(HfCondition path)
    {
        for (int i = 0; i < HfCondition.All.Count; i++) if (HfCondition.All[i] == path) return i;
        return path == HfCondition.Flat ? 5 : 6;
    }

    /// <summary>The audio heard over the path at this signal-to-noise ratio (dB over 2.5 kHz), with a second of
    /// noise either side of the signal.</summary>
    public static float[] Heard(float[] signal, HfCondition path, double snrDb, int seed)
    {
        int pathIndex = PathIndex(path);
        var audio = new float[signal.Length + 2 * Rate];
        Array.Copy(signal, 0, audio, Rate, signal.Length);
        var heard = HfChannel.Apply(audio, path, seed * 7919 + pathIndex);
        return TestAudio.AddNoise(heard, snrDb, seed * 104729 + (int)(snrDb * 31) + pathIndex);
    }
}
