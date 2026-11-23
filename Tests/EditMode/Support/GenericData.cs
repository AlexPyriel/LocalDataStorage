using System;

namespace LocalDataStorage.Tests.EditMode
{
    [Serializable]
    internal sealed class GenericData<T> : LocalData
    {
        public T Value;
    }
}
