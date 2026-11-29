using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(32)]
    internal sealed class Version32Data : LocalData
    {
        public int Value;
    }
}
