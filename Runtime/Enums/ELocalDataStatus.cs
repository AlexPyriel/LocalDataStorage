namespace GDF.LocalDataStorage
{
    /// <summary>State of a stored payload. Tells "there is no save" apart from "there is a save that cannot be used".</summary>
    public enum ELocalDataStatus
    {
        /// <summary>Nothing is stored.</summary>
        Missing = 0,

        /// <summary>A usable payload exists, possibly only as the backup copy.</summary>
        Available = 1,

        /// <summary>Every copy is damaged. Saving is allowed and sets the damaged copy aside.</summary>
        Damaged = 2,

        /// <summary>
        /// An intact payload that this build cannot use: written by a newer build, missing a migration step, with JSON
        /// that does not fit its class, or unreadable right now. Saving throws until the payload is deleted explicitly.
        /// </summary>
        Blocked = 3,
    }
}
