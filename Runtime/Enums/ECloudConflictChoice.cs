namespace GDF.LocalDataStorage
{
    /// <summary>Copy kept by an <see cref="ICloudConflictResolver"/>.</summary>
    public enum ECloudConflictChoice
    {
        /// <summary>Keep the device data and upload it over the cloud copy.</summary>
        KeepLocal = 0,

        /// <summary>Replace the device data with the cloud copy. The replaced local entries remain as their <c>.bak</c>.</summary>
        KeepCloud = 1,
    }
}
