using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace ShowCardStats
{
	internal static class BoardEntitySnapshot
	{
		private const int MaximumAttempts = 3;

		public static bool TryCreate(Player? player, Func<Entity, bool>? additionalFilter, out List<Entity> board)
		{
			board = new List<Entity>();
			if(player == null)
				return false;

			for(var attempt = 0; attempt < MaximumAttempts; attempt++)
			{
				try
				{
					var entities = player.Board.Where(entity => entity.TakesBoardSlot);
					if(additionalFilter != null)
						entities = entities.Where(additionalFilter);
					// Match HDT OverlayWindow.Update ordering so target indices stay aligned with ellipses.
					board = entities.OrderBy(entity => entity.GetTag(GameTag.ZONE_POSITION)).ToList();
					return true;
				}
				catch(InvalidOperationException)
				{
				}
			}
			return false;
		}
	}
}
