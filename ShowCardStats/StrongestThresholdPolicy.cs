using System;

namespace ShowCardStats
{
	public static class StrongestThresholdPolicy
	{
		public static bool IsExceeded(long attack, long health, string metric, long threshold)
		{
			var safeAttack = StatsFormatter.Clamp(attack);
			var safeHealth = StatsFormatter.Clamp(health);
			long score;
			if(string.Equals(metric, PluginSettings.StrongestMetricAttack, StringComparison.Ordinal))
				score = safeAttack;
			else if(string.Equals(metric, PluginSettings.StrongestMetricHealth, StringComparison.Ordinal))
				score = safeHealth;
			else
				score = safeAttack > long.MaxValue - safeHealth ? long.MaxValue : safeAttack + safeHealth;

			return score > threshold;
		}
	}
}
