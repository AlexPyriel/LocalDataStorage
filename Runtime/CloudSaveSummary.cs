using System;

namespace GDF.LocalDataStorage
{
    /// <summary>Describes an uploaded bundle for platform metadata, such as the description and time of a Saved Games entry.</summary>
    public sealed class CloudSaveSummary
    {
        /// <summary>Creates the summary.</summary>
        /// <param name="savedAtUtc">When the uploaded data last changed on the device.</param>
        /// <param name="deviceName">Name of the device that uploaded it.</param>
        public CloudSaveSummary(DateTime savedAtUtc, string deviceName)
        {
            SavedAtUtc = savedAtUtc;
            DeviceName = deviceName ?? string.Empty;
        }

        /// <summary>When the uploaded data last changed on the device, by the device clock.</summary>
        public DateTime SavedAtUtc { get; }

        /// <summary>Name of the device that uploaded the bundle.</summary>
        public string DeviceName { get; }
    }
}
