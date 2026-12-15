using System;

namespace CoopQuest
{
    internal sealed class QuestRecord
    {
        public string HeroId = string.Empty;
        public string QuestId = string.Empty;
        public string GiverHeroId = string.Empty;
        public string Title = string.Empty;
        public string Body = string.Empty;
        public string Objective = string.Empty;
        public int Current;
        public int Max = 1;

        public bool SameContent(QuestRecord other)
        {
            if (other == null)
            {
                return false;
            }

            return string.Equals(HeroId, other.HeroId, StringComparison.Ordinal)
                && string.Equals(QuestId, other.QuestId, StringComparison.Ordinal)
                && string.Equals(GiverHeroId, other.GiverHeroId, StringComparison.Ordinal)
                && string.Equals(Title, other.Title, StringComparison.Ordinal)
                && string.Equals(Body, other.Body, StringComparison.Ordinal)
                && string.Equals(Objective, other.Objective, StringComparison.Ordinal)
                && Current == other.Current
                && Max == other.Max;
        }
    }
}
