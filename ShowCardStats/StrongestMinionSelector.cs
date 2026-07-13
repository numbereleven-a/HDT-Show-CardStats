using System;
using System.Collections.Generic;

namespace ShowCardStats
{
	public readonly struct MinionStatsCandidate
	{
		public MinionStatsCandidate(long attack, long health)
		{
			Attack = attack;
			Health = health;
		}

		public long Attack { get; }
		public long Health { get; }
	}

	public static class StrongestMinionSelector
	{
		public static int SelectIndex(IReadOnlyList<MinionStatsCandidate> candidates, string? metric)
		{
			if(candidates == null)
				throw new ArgumentNullException(nameof(candidates));
			if(candidates.Count == 0)
				return -1;

			var normalizedMetric = PluginSettings.CanonicalizeStrongestMetric(metric);
			var bestIndex = 0;
			var bestScore = GetScore(candidates[0], normalizedMetric);
			for(var i = 1; i < candidates.Count; i++)
			{
				var score = GetScore(candidates[i], normalizedMetric);
				if(score <= bestScore)
					continue;
				bestIndex = i;
				bestScore = score;
			}
			return bestIndex;
		}

		public static long GetScore(MinionStatsCandidate candidate, string? metric)
		{
			metric = PluginSettings.CanonicalizeStrongestMetric(metric);
			var attack = Math.Max(0, candidate.Attack);
			var health = Math.Max(0, candidate.Health);
			if(metric == PluginSettings.StrongestMetricAttack)
				return attack;
			if(metric == PluginSettings.StrongestMetricHealth)
				return health;
			return attack > long.MaxValue - health ? long.MaxValue : attack + health;
		}
	}
}
