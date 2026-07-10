using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
			stats = null;
			if(TryResolveByOverlayHitTest(out stats))
				return true;

			return TryResolveByDelayedMouseOver(out stats);
		}

		private static bool TryResolveByDelayedMouseOver(out ResolvedStats? stats)
		{
			stats = null;
			try
			{
				var overlay = Core.Overlay;
				if(overlay == null)
					return false;

				var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				var mouseOver = overlay.GetType().GetField("_entityMouseOver", flags)?.GetValue(overlay);
				var entity = mouseOver?.GetType().GetField("_current", flags)?.GetValue(mouseOver) as Entity;
				if(entity == null)
					return false;

				if(!IsCurrentBoardEntity(entity))
					return false;

				return TryCreateStats(entity, out stats);
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Delayed mouse-over entity lookup failed: " + ex.Message);
				return false;
			}
		}

		private static bool TryResolveByOverlayHitTest(out ResolvedStats? stats)
		{
			stats = null;
			try
			{
				var overlay = Core.Overlay;
				if(overlay == null)
					return false;

				var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				var canvas = overlay.GetType().GetField("CanvasInfo", flags)?.GetValue(overlay) as FrameworkElement;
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

				return TryHitBoardByOverlayTargets(overlay, "OppBoardItemsControl", BoardSide.Opponent, cursor, out stats)
				       || TryHitBoardByOverlayTargets(overlay, "PlayerBoardItemsControl", BoardSide.Player, cursor, out stats);
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Overlay hit-test failed: " + ex.Message);
				return false;
			}
		}

		private static bool TryHitBoardByOverlayTargets(object overlay, string itemsControlFieldName, BoardSide side, Point cursor, out ResolvedStats? stats)
		{
			stats = null;
			try
			{
				var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				var overlayType = overlay.GetType();
				var itemsControl = overlayType.GetField(itemsControlFieldName, flags)?.GetValue(overlay) as ItemsControl;
				var getTargets = overlayType.GetMethod("GetBoardHoverTargets", flags);
				var ellipseContains = overlayType.GetMethod("EllipseContains", flags);
				if(itemsControl == null || getTargets == null || ellipseContains == null)
					return false;

				var targets = getTargets.Invoke(overlay, new object[] { itemsControl }) as IEnumerable<Ellipse>;
				if(targets == null)
					return false;

				var board = GetBoardSlots(side).ToList();
				var index = 0;
				foreach(var ellipse in targets)
				{
					if(index < board.Count && ellipse != null && ellipseContains.Invoke(overlay, new object[] { ellipse, cursor }) is true)
						return TryCreateStats(board[index], out stats);
					index++;
				}
				return false;
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Board target hit-test failed: " + ex.Message);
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

		private static bool IsCurrentBoardEntity(Entity entity)
			=> entity.IsMinion
			   && entity.IsInPlay
			   && entity.TakesBoardSlot
			   && (GetBoardSlots(BoardSide.Player).Any(x => ReferenceEquals(x, entity) || x.Id == entity.Id)
			       || GetBoardSlots(BoardSide.Opponent).Any(x => ReferenceEquals(x, entity) || x.Id == entity.Id));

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
