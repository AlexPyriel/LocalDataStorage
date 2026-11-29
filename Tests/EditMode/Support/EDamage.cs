namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Ways a save file gets damaged on a device.</summary>
    public enum EDamage
    {
        /// <summary>Zero-length file, typical after a power loss.</summary>
        Empty,

        /// <summary>The tail of the file is missing.</summary>
        Truncated,

        /// <summary>The content is replaced by unrelated bytes.</summary>
        Garbage,

        /// <summary>A single bit changed.</summary>
        FlippedBit,
    }
}
