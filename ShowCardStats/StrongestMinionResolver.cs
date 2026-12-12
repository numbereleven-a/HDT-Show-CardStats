using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace ShowCardStats
{
	internal sealed class StrongestMinionResolver
	{
		// A successful read with no minions returns null. A failed read is inconclusive.
		public bool TryReadBoardMvp(string metric, out ResolvedStats? stats)
		{
			stats = null;
			var game = Core.Game;
			if(game == null || !game.IsBattlegroundsMatch || game.Player == null)
				return false;

			if(!BoardEntitySnapshot.TryCreate(game.Player, entity => entity.IsMinion, out var board))
				return false;
			if(board.Count == 0)
				return true;

			var candidates = board
				.Select(x => new MinionStatsCandidate(x.Attack, x.Health))
				.ToList();
			var index = StrongestMinionSelector.SelectIndex(candidates, metric);
			if(index < 0 || index >= board.Count)
				return false;

			var entity = board[index];
			var selected = candidates[index];
			var cardId = !string.IsNullOrEmpty(entity.Info?.LatestCardId) ? entity.Info!.LatestCardId : entity.CardId;
			var card = Database.GetCardFromId(cardId);
			stats = new ResolvedStats(
				cardId,
				card,
				selected.Attack,
				selected.Health,
				entity.HasTag(GameTag.PREMIUM));
			return true;
		}
	}
}
