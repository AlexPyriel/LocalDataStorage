using System;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Marks a <see cref="LocalData"/> type as part of the cloud save. Only marked types travel to the cloud through
    /// <see cref="ICloudSaveSync"/>: progress belongs there, device settings (volume, graphics) stay on the device.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CloudSyncAttribute : Attribute
    {
    }
}
