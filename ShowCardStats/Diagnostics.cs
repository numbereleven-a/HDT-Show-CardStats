using System.Runtime.CompilerServices;
using Hearthstone_Deck_Tracker.Utility.Logging;

namespace ShowCardStats
{
	internal static class Diagnostics
	{
		private const string Prefix = "[ShowCardStats] ";

		public static void Debug(string message, [CallerMemberName] string caller = "")
			=> Log.Debug(Prefix + message, caller, string.Empty);

		public static void Info(string message, [CallerMemberName] string caller = "")
			=> Log.Info(Prefix + message, caller, string.Empty);

		public static void Warn(string message, [CallerMemberName] string caller = "")
			=> Log.Warn(Prefix + message, caller, string.Empty);
	}
}
