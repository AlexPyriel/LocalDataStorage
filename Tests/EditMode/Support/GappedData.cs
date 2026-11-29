using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(3)]
    internal sealed class GappedData : LocalData
    {
        public int Value;
    }
}
