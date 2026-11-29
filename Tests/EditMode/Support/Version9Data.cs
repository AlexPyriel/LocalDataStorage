using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(9)]
    internal sealed class Version9Data : LocalData
    {
        public int Value;
    }
}
