using Hearthstone_Deck_Tracker.Utility.Logging;

namespace ShowCardStats
{
	internal static class Diagnostics
	{
		private const string Prefix = "[ShowCardStats] ";

		public static void Debug(string message) => Log.Debug(Prefix + message);

		public static void Info(string message) => Log.Info(Prefix + message);

		public static void Warn(string message) => Log.Warn(Prefix + message);
	}
}
