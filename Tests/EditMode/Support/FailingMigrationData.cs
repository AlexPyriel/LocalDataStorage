using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(2)]
    internal sealed class FailingMigrationData : LocalData
    {
        public int Value;
    }
}
