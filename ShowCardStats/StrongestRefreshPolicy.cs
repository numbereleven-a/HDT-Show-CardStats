namespace ShowCardStats
{
	public static class StrongestRefreshPolicy
	{
		public static bool CanRefreshAutomatically(
			bool enabled,
			bool isBattlegroundsMatch,
			bool isInMenu,
			bool isCombatPhase,
			bool updateDuringCombat)
		{
			return enabled
			       && isBattlegroundsMatch
			       && !isInMenu
			       && (!isCombatPhase || updateDuringCombat);
		}
	}
}
