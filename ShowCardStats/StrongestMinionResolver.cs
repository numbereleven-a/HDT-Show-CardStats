using System.Linq;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace ShowCardStats
{
	internal sealed class StrongestMinionResolver
	{
		public bool TryResolve(string metric, out ResolvedStats? stats)
		{
			stats = null;
			var game = Core.Game;
			if(game == null || !game.IsBattlegroundsMatch || game.Player == null)
				return false;

			var board = game.Player.Board
				.Where(x => x.TakesBoardSlot && x.IsInPlay && x.IsMinion)
				.OrderBy(x => x.ZonePosition)
				.ToList();
			if(board.Count == 0)
				return false;

			var candidates = board
				.Select(x => new MinionStatsCandidate(x.Attack, x.Health))
				.ToList();
			var index = StrongestMinionSelector.SelectIndex(candidates, metric);
			if(index < 0 || index >= board.Count)
				return false;

			var entity = board[index];
			var card = Database.GetCardFromId(entity.CardId);
			stats = new ResolvedStats(entity.CardId, card, entity.Attack, entity.Health);
			return true;
		}
	}
}
