namespace ShowCardStats
{
	internal sealed class WarbandsStatsResolver
	{
		public bool TryResolve(out ResolvedStats? stats)
		{
			stats = null;
			Diagnostics.Debug("Last 5 Warbands is not resolved because current HDT public state does not expose warband card entities from that Hearthstone menu.");
			return false;
		}
	}
}
