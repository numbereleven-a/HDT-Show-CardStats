using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.Utility;

namespace ShowCardStats
{
	internal enum BoardSide
	{
		Player,
		Opponent,
	}

	internal sealed class BattlegroundsEntityResolver
	{
		public bool TryResolve(out ResolvedStats? stats)
		{
			stats = null;
			var game = Core.Game;
			if(game == null || !game.IsBattlegroundsMatch)
				return false;

			return TryResolveByCursor(out stats);
		}

		private static bool TryResolveByCursor(out ResolvedStats? stats)
		{
			return TryResolveByOverlayHitTest(out stats);
		}

		private static bool TryResolveByOverlayHitTest(out ResolvedStats? stats)
		{
			stats = null;
			try
			{
				var overlay = Core.Overlay;
				if(overlay == null)
					return false;

				var api = HdtBoardHitTestApi.TryGet(overlay);
				if(api == null)
					return false;
				var canvas = api.GetCanvas(overlay);
				if(canvas == null || !canvas.IsVisible)
					return false;

				Point cursor;
				try
				{
					var mouse = User32.GetMousePos();
					cursor = canvas.PointFromScreen(new Point(mouse.X, mouse.Y));
				}
				catch(InvalidOperationException)
				{
					return false;
				}

				return TryHitBoardByOverlayTargets(overlay, api, BoardSide.Opponent, cursor, out stats)
				       || TryHitBoardByOverlayTargets(overlay, api, BoardSide.Player, cursor, out stats);
			}
			catch(Exception ex)
			{
				HdtBoardHitTestApi.LogInvocationFailure(ex);
				return false;
			}
		}

		private static bool TryHitBoardByOverlayTargets(
			object overlay,
			HdtBoardHitTestApi api,
			BoardSide side,
			Point cursor,
			out ResolvedStats? stats)
		{
			stats = null;
			try
			{
				var itemsControl = api.GetBoard(overlay, side);
				if(itemsControl == null)
					return false;

				var targets = api.GetTargets(overlay, itemsControl);
				if(targets == null)
					return false;

				var board = GetBoardSlots(side).ToList();
				var index = 0;
				foreach(var ellipse in targets)
				{
					if(index < board.Count && ellipse != null && api.Contains(overlay, ellipse, cursor))
						return TryCreateStats(board[index], out stats);
					index++;
				}
				return false;
			}
			catch(Exception ex)
			{
				HdtBoardHitTestApi.LogInvocationFailure(ex);
				return false;
			}
		}

		private static bool TryCreateStats(Entity entity, out ResolvedStats? stats)
		{
			stats = null;
			if(!entity.IsMinion)
				return false;

			var card = Database.GetCardFromId(entity.CardId);
			stats = new ResolvedStats(entity.CardId, card, entity.Attack, entity.Health);
			return true;
		}

		private static IEnumerable<Entity> GetBoardSlots(BoardSide side)
		{
			var player = side == BoardSide.Player ? Core.Game.Player : Core.Game.Opponent;
			if(player == null)
				return Enumerable.Empty<Entity>();
			return player.Board
				.Where(x => x.TakesBoardSlot && x.IsInPlay)
				.OrderBy(x => x.ZonePosition);
		}
	}
}
