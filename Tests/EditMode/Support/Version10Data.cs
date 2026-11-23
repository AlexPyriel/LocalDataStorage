using System;

namespace LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(10)]
    internal sealed class Version10Data : LocalData
    {
        public int Value;
    }
}
