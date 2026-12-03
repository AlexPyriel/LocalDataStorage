using System;
using System.Collections.Generic;

namespace GDF.LocalDataStorage.Tests.EditMode
{
    [Serializable]
    internal sealed class RewardsData : LocalData
    {
        public Reward Main;

        public List<Reward> Rewards = new List<Reward>();
    }
}
