using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(91)]
    internal sealed class Version91Data : LocalData
    {
        public int Value;
    }
}
