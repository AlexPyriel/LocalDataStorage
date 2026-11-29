using System;

namespace GDF.LocalDataStorage
{
    /// <summary>
    /// Thrown by a save that would destroy a stored payload this build cannot use
    /// (see <see cref="ELocalDataStatus.Blocked"/>). The stored bytes stay untouched.
    /// </summary>
    public sealed class LocalDataWriteBlockedException : InvalidOperationException
    {
        /// <summary>Creates the exception.</summary>
        /// <param name="dataType">Type whose save was refused.</param>
        /// <param name="slot">Slot of the save.</param>
        /// <param name="reason">Why the stored payload cannot be used.</param>
        public LocalDataWriteBlockedException(Type dataType, string slot, string reason)
            : base($"[LocalDataStorage] Refused to overwrite {dataType?.Name} (slot '{slot}'): {reason}")
        {
            DataType = dataType;
            Slot = slot;
        }

        /// <summary>Type whose save was refused.</summary>
        public Type DataType { get; }

        /// <summary>Slot of the save.</summary>
        public string Slot { get; }
    }
}
