using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(300)]
    internal sealed class Version300Data : LocalData
    {
        public int Value;
    }
}
