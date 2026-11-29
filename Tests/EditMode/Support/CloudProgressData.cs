using System;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Progress that travels to the cloud.</summary>
    [Serializable]
    [CloudSync]
    internal sealed class CloudProgressData : LocalData
    {
        public int Level;
    }
}
