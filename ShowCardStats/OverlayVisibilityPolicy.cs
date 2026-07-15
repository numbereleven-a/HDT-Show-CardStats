namespace ShowCardStats
{
	public static class OverlayVisibilityPolicy
	{
		public static bool CanShow(
			bool hearthstoneWindowExists,
			bool hearthstoneIsMinimized,
			bool hearthstoneIsForeground)
		{
			return hearthstoneWindowExists
			       && !hearthstoneIsMinimized
			       && hearthstoneIsForeground;
		}
	}
}
