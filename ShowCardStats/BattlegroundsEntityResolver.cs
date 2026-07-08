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
	internal sealed class BattlegroundsEntityResolver
	{
		private static readonly TimeSpan HoverMaxAge = TimeSpan.FromSeconds(1);

		public bool TryResolve(HoverState? hoverState, out ResolvedStats? stats)
		{
			stats = null;
			var game = Core.Game;
			if(game == null || !game.IsBattlegroundsMatch)
				return false;

			if(TryResolveByCursor(out stats))
				return true;

			if(hoverState == null || DateTime.UtcNow - hoverState.TimestampUtc > HoverMaxAge)
			{
				Diagnostics.Debug("No recent Battlegrounds minion hover state.");
				return false;
			}

			var board = GetBoard(hoverState.Side).ToList();
			if(board.Count == 0)
				return false;

			var candidates = board
				.Where(x => string.Equals(x.CardId, hoverState.CardId, StringComparison.OrdinalIgnoreCase))
				.ToList();
			if(candidates.Count == 0)
			{
				Diagnostics.Debug("Hovered card was not found in current board entities.");
				return false;
			}

			var entity = ChooseCandidate(candidates, hoverState.Side);
			return TryCreateStats(entity, out stats);
		}

		private static bool TryResolveByCursor(out ResolvedStats? stats)
		{
			stats = null;
			if(TryResolveByOverlayHitTest(out stats))
				return true;

			if(TryResolveByDelayedMouseOver(out stats))
				return true;

			if(!TryGetCursorBoardSide(out var side, out var relativeX))
				return false;

			var board = GetBoardSlots(side).ToList();
			if(board.Count == 0)
				return false;

			var index = TryGetBoardIndex(relativeX, board.Count);
			if(index == null)
				return false;

			var entity = board.ElementAtOrDefault(index.Value);
			if(entity == null)
				return false;

			return TryCreateStats(entity, out stats);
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

		private static IEnumerable<Entity> GetBoard(BoardSide side)
			=> GetBoardSlots(side).Where(x => x.IsMinion);

		private static IEnumerable<Entity> GetBoardSlots(BoardSide side)
		{
			var player = side == BoardSide.Player ? Core.Game.Player : Core.Game.Opponent;
			if(player == null)
				return Enumerable.Empty<Entity>();
			return player.Board
				.Where(x => x.TakesBoardSlot && x.IsInPlay)
				.OrderBy(x => x.ZonePosition);
		}

		private static Entity ChooseCandidate(IReadOnlyList<Entity> candidates, BoardSide side)
		{
			if(candidates.Count == 1)
				return candidates[0];

			var approximateZonePosition = TryGetApproximateZonePosition(side);
			if(approximateZonePosition.HasValue)
			{
				return candidates
					.OrderBy(x => Math.Abs(x.ZonePosition - approximateZonePosition.Value))
					.ThenBy(x => x.ZonePosition)
					.First();
			}

			Diagnostics.Debug("Multiple matching minions found; using the leftmost matching entity.");
			return candidates.OrderBy(x => x.ZonePosition).First();
		}

		private static int? TryGetApproximateZonePosition(BoardSide side)
		{
			if(!TryGetCursorBoardSide(out var detectedSide, out var relativeX) || detectedSide != side)
				return null;

			var count = GetBoard(side).Count();
			var index = TryGetBoardIndex(relativeX, count);
			if(index == null)
				return null;

			return GetBoard(side).ElementAtOrDefault(index.Value)?.ZonePosition;
		}

		private static bool TryGetCursorBoardSide(out BoardSide side, out double relativeX)
		{
			side = BoardSide.Player;
			relativeX = 0;
			var overlay = Core.Overlay;
			if(overlay == null || overlay.ActualWidth <= 0 || overlay.ActualHeight <= 0)
				return false;

			var mouse = User32.GetMousePos();
			Point point;
			try
			{
				point = overlay.PointFromScreen(new Point(mouse.X, mouse.Y));
			}
			catch(InvalidOperationException)
			{
				return false;
			}

			relativeX = point.X;
			var relativeY = point.Y;
			if(relativeX < 0 || relativeX > overlay.ActualWidth || relativeY < 0 || relativeY > overlay.ActualHeight)
				return false;

			var boardHeight = overlay.BoardHeight > 0 ? overlay.BoardHeight : overlay.ActualHeight * 0.158;
			var opponentTop = overlay.ActualHeight / 2 - boardHeight - overlay.ActualHeight * 0.045;
			var opponentBottom = opponentTop + boardHeight;
			var playerTop = overlay.ActualHeight / 2 - overlay.ActualHeight * 0.03;
			var playerBottom = playerTop + boardHeight;
			if(relativeY >= opponentTop && relativeY <= opponentBottom)
				side = BoardSide.Opponent;
			else if(relativeY >= playerTop && relativeY <= playerBottom)
				side = BoardSide.Player;
			else
				return false;

			return true;
		}

		private static int? TryGetBoardIndex(double relativeX, int boardCount)
		{
			if(boardCount <= 0)
				return null;

			var overlay = Core.Overlay;
			if(overlay == null)
				return null;

			var margin = overlay.MinionMargin;
			var itemWidth = overlay.MinionWidth + margin.Left + margin.Right;
			if(itemWidth <= 0)
				return null;

			var groupWidth = itemWidth * boardCount;
			var boardWidth = overlay.BoardWidth > 0 ? overlay.BoardWidth : overlay.ActualWidth;
			var groupLeft = (boardWidth - groupWidth) / 2;
			var groupRight = groupLeft + groupWidth;
			if(relativeX < groupLeft || relativeX > groupRight)
				return null;

			var index = (int)Math.Floor((relativeX - groupLeft) / itemWidth);
			return Math.Max(0, Math.Min(boardCount - 1, index));
		}
	}
}
