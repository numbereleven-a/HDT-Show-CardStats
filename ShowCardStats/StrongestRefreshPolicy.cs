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

		public static bool ShouldScheduleInitialRefresh(
			bool forceRefresh,
			bool metricChanged,
			bool thresholdChanged,
			bool canRefreshAfterCombatSettingChange,
			bool enabledChanged,
			bool enabled)
		{
			return forceRefresh
			       || metricChanged
			       || thresholdChanged
			       || canRefreshAfterCombatSettingChange
			       || (enabledChanged && enabled);
		}
	}
}
