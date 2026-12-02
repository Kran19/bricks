using System;
using UnityEngine;

namespace AmazingBricks
{
    [Serializable]
    public class MedalSpriteSet
    {
        public Sprite noneMedal;
        public Sprite bronzeMedal;
        public Sprite silverMedal;
        public Sprite goldMedal;
        public Sprite platinumMedal;

        public Sprite GetSprite(RewardMedalType medalType)
        {
            switch (medalType)
            {
                case RewardMedalType.Bronze:
                    return bronzeMedal != null ? bronzeMedal : goldMedal;
                case RewardMedalType.Silver:
                    return silverMedal != null ? silverMedal : goldMedal;
                case RewardMedalType.Gold:
                    return goldMedal;
                case RewardMedalType.Platinum:
                    return platinumMedal != null ? platinumMedal : goldMedal;
                default:
                    return noneMedal != null ? noneMedal : goldMedal;
            }
        }
    }
}
