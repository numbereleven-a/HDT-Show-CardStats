using System;

namespace ShowCardStats
{
	internal enum BoardSide
	{
		Player,
		Opponent,
	}

	internal sealed class HoverState
	{
		public HoverState(string? cardId, BoardSide side, DateTime timestampUtc)
		{
			CardId = cardId;
			Side = side;
			TimestampUtc = timestampUtc;
		}

		public string? CardId { get; }
		public BoardSide Side { get; }
		public DateTime TimestampUtc { get; }
	}
}
