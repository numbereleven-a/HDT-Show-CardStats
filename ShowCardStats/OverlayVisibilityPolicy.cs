namespace ShowCardStats
{
	public static class OverlayVisibilityPolicy
	{
		public static bool CanShow(
			bool hearthstoneWindowExists,
			bool hearthstoneIsMinimized,
			bool hearthstoneIsForeground,
			bool hideWhenInactive)
		{
			return hearthstoneWindowExists
			       && !hearthstoneIsMinimized
			       && (hearthstoneIsForeground || !hideWhenInactive);
		}
	}
}
