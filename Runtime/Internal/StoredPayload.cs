namespace GDF.LocalDataStorage.Internal
{
    /// <summary>Result of inspecting what is stored under a key, before anything is loaded or overwritten.</summary>
    internal readonly struct StoredPayload
    {
        private StoredPayload(ELocalDataStatus status, string json, string problem, bool primaryDamaged, bool fromBackup)
        {
            Status = status;
            Json = json;
            Problem = problem;
            PrimaryDamaged = primaryDamaged;
            FromBackup = fromBackup;
        }

        /// <summary>State of the payload.</summary>
        public ELocalDataStatus Status { get; }

        /// <summary>JSON of the current schema when <see cref="ELocalDataStatus.Available"/>.</summary>
        public string Json { get; }

        /// <summary>Why the payload cannot be used.</summary>
        public string Problem { get; }

        /// <summary>The current entry exists but is damaged and must not become the backup.</summary>
        public bool PrimaryDamaged { get; }

        /// <summary>The JSON came from the backup copy.</summary>
        public bool FromBackup { get; }

        /// <summary>Nothing is stored.</summary>
        public static StoredPayload Missing() => new(ELocalDataStatus.Missing, null, null, false, false);

        /// <summary>A usable payload was found.</summary>
        public static StoredPayload Available(string json, bool primaryDamaged, bool fromBackup) =>
            new(ELocalDataStatus.Available, json, null, primaryDamaged, fromBackup);

        /// <summary>No intact copy is left.</summary>
        public static StoredPayload Damaged() =>
            new(ELocalDataStatus.Damaged, null, "every stored copy is damaged.", true, false);

        /// <summary>An intact payload must be kept as it is.</summary>
        public static StoredPayload Blocked(string problem) => new(ELocalDataStatus.Blocked, null, problem, false, false);
    }
}
