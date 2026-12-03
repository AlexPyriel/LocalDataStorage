using System;
using UnityEngine;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>Stand-in for a typed catalog ID: text in one private serialized field, no parameterless constructor.</summary>
    [Serializable]
    internal sealed class TestId
    {
        [SerializeField]
        private string _value;

        public TestId(string value)
        {
            _value = value;
        }

        public string Value => _value;
    }
}
