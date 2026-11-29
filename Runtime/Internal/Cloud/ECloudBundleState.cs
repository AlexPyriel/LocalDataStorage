namespace GDF.LocalDataStorage.Internal
{
    /// <summary>What <see cref="CloudBundle.Read"/> found in downloaded bytes.</summary>
    internal enum ECloudBundleState
    {
        /// <summary>A signed bundle this package can read.</summary>
        Intact = 0,

        /// <summary>Not a bundle, or its signature does not match: treated as an empty cloud.</summary>
        Damaged = 1,

        /// <summary>A signed bundle in a format written by a newer package.</summary>
        NewerFormat = 2,
    }
}
