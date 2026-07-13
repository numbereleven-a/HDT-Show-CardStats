using System;

namespace ShowCardStats
{
	public static class StrongestChangeDetector
	{
		public static bool HasChanged(
			string? previousCardId,
			long previousAttack,
			long previousHealth,
			string? currentCardId,
			long currentAttack,
			long currentHealth)
		{
			return !string.Equals(previousCardId, currentCardId, StringComparison.Ordinal)
			       || StatsFormatter.Clamp(previousAttack) != StatsFormatter.Clamp(currentAttack)
			       || StatsFormatter.Clamp(previousHealth) != StatsFormatter.Clamp(currentHealth);
		}
	}
}
