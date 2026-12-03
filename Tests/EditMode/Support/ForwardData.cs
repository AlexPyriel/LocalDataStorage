using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    /// <summary>A save read by an older build: fields it does not know are kept and written back.</summary>
    [Serializable]
    internal sealed class ForwardData : LocalData
    {
        public int Known;

        [JsonExtensionData]
        private IDictionary<string, JToken> _unknown = new Dictionary<string, JToken>();
    }
}
