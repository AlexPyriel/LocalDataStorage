using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>One member of every kind the field rules decide on.</summary>
    [Serializable]
    internal sealed class FieldRulesData : LocalData
    {
        public int Public;

        [SerializeField]
        private int _private;

        [NonSerialized]
        public int Skipped;

        public List<string> Tags = new List<string> { "default" };

        public Dictionary<string, int> Counts = new Dictionary<string, int>();

        public Dictionary<EDamage, int> ByDamage = new Dictionary<EDamage, int>();

        public Vector3 Position;

        public Vector2Int Cell;

        public Rect Area;

        public Bounds Box;

        public Color Tint;

        public TestId Weapon;

        public List<TestId> Bag = new List<TestId>();

        public string When;

        [JsonProperty("extra")]
        public int Extra { get; set; }

        public int Private
        {
            get => _private;
            set => _private = value;
        }

        public int Doubled => _private * 2;
    }
}
