namespace GDF.LocalDataStorage
{
    /// <summary>Outcome of one <see cref="ICloudSaveSync.SyncAsync"/> attempt.</summary>
    public enum ECloudSyncResult
    {
        /// <summary>No cloud provider is registered; nothing was done.</summary>
        Disabled = 0,

        /// <summary>The device and the cloud already held the same data.</summary>
        UpToDate = 1,

        /// <summary>The cloud copy replaced the local data; <see cref="ICloudSaveSync.DataApplied"/> was raised when anything changed.</summary>
        Applied = 2,

        /// <summary>The local data was uploaded.</summary>
        Uploaded = 3,

        /// <summary>The cloud could not be reached, nobody is signed in, or the request timed out. Local changes stay pending.</summary>
        Unavailable = 4,

        /// <summary>The cloud copy was written by a newer build of the game. It is neither applied nor overwritten.</summary>
        NeedsGameUpdate = 5,
    }
}
