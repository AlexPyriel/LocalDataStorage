using System;

namespace LocalDataStorage.Tests.EditMode
{
    [Serializable]
    [DataVersion(123)]
    internal sealed class Version123Data : LocalData
    {
        public int Value;
    }
}
