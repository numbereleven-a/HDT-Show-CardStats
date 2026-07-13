namespace ShowCardStats
{
	public static class MvpCombatMemory
	{
		public static bool ShouldReplace(
			MinionStatsCandidate best,
			MinionStatsCandidate current,
			string? metric)
		{
			var bestScore = StrongestMinionSelector.GetScore(best, metric);
			var currentScore = StrongestMinionSelector.GetScore(current, metric);
			return currentScore > bestScore;
		}
	}
}
