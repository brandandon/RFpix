// PictureKind.cs - the three kinds of picture RFpix keeps apart (Dan, Dec 16, 2026): digital (HamDRM and RF-FM+),
// analog SSTV, and RF-Hybrid. Each has its own folder in Received (Digital, Analog, RF-Hybrid), its own list on the
// Gallery's Received tab, its own folder of website copies, and its own upload settings (Settings > FTP server).
// Until then RF-Hybrid went with analog (0.9.1) or digital (0.9.0 and earlier); those pictures are moved once
// (PictureFolders.MoveHybridPictures).

namespace RFpix.Gallery;

public enum PictureKind { Digital, Analog, Hybrid }

public static class PictureKinds
{
    /// <summary>All three, in the order they're shown: Digital, Analog, RF-Hybrid.</summary>
    public static readonly PictureKind[] All = { PictureKind.Digital, PictureKind.Analog, PictureKind.Hybrid };

    /// <summary>Its folder's name (in Received, and in the website copies folder), which is also its name on the
    /// screen: Digital, Analog or RF-Hybrid.</summary>
    public static string Name(this PictureKind kind) => kind switch
    {
        PictureKind.Analog => "Analog",
        PictureKind.Hybrid => "RF-Hybrid",
        _ => "Digital",
    };
}
