using Hearthstone_Deck_Tracker.Hearthstone;

namespace ShowCardStats
{
	public sealed class ResolvedStats
	{
		public ResolvedStats(string? cardId, Card? card, long attack, long health)
		{
			CardId = cardId;
			Card = card;
			Attack = attack;
			Health = health;
		}

		public string? CardId { get; }
		public Card? Card { get; }
		public long Attack { get; }
		public long Health { get; }
	}
}
