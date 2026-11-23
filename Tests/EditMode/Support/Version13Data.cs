using System;

namespace LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(13)]
    internal sealed class Version13Data : LocalData
    {
        public int Value;
    }
}
