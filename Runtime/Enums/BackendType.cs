namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Pluggable storage backend selection for <see cref="ILocalDataStorage"/>. The default backend
    /// is chosen by the installer; a per-type <see cref="StorageAttribute"/> can override it.
    /// </summary>
    public enum BackendType
    {
        /// <summary>
        /// Blobs stored as <see cref="UnityEngine.PlayerPrefs"/> strings. Small and synchronous, but without a backup
        /// copy: a damaged entry is lost. Not suitable for payloads larger than a few hundred kilobytes.
        /// </summary>
        PlayerPrefs = 0,

        /// <summary>
        /// Blobs stored as individual files under <c>Application.persistentDataPath/&lt;subPath&gt;/</c>, one per
        /// <c>(type, slot)</c> pair, with a flushed atomic write and a <c>.bak</c> copy. Preferred for progress and
        /// larger payloads. Cloud saves go through <see cref="ICloudSaveSync"/> with the game's own <see cref="ICloudSaveProvider"/>.
        /// </summary>
        File = 1,
    }
}
