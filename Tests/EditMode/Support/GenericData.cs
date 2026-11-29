using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    internal sealed class GenericData<T> : LocalData
    {
        public T Value;
    }
}
