namespace GDF.LocalDataStorage
{
    /// <summary>Why a <see cref="CloudConflict"/> was raised.</summary>
    public enum ECloudConflictReason
    {
        /// <summary>
        /// The device and the cloud both changed since they last matched, for example after offline play on two devices,
        /// or on the first sync of a device that already had progress.
        /// </summary>
        BothChanged = 0,

        /// <summary>A different account signed in on this device: the local data and the cloud copy may belong to different players.</summary>
        AccountChanged = 1,
    }
}
