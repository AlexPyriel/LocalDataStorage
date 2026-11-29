using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(265)]
    internal sealed class Version265Data : LocalData
    {
        public int Value;
    }
}
