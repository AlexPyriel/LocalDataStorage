using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(8)]
    internal sealed class Version8Data : LocalData
    {
        public int Value;
    }
}
