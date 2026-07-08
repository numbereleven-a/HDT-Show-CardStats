using System;
using ShowCardStats;

namespace ShowCardStats.Tests
{
	internal static class Program
	{
		private static int Main()
		{
			AssertEqual(0L, StatsFormatter.Clamp(-1), "negative values clamp to zero");
			AssertEqual(0L, StatsFormatter.Clamp(0), "zero remains zero");
			AssertEqual(2147483647L, StatsFormatter.Clamp(2147483647L), "max remains max");
			AssertEqual(2147483647L, StatsFormatter.Clamp(2147483648L), "above max clamps");
			AssertEqual("2147483647", StatsFormatter.Format(9999999999L, false), "plain max formatting");
			AssertEqual("2,147,483,647", StatsFormatter.Format(9999999999L, true), "separator max formatting");
			AssertEqual("0", StatsFormatter.Format(-50, false), "negative formatting");
			AssertEqual(true, PluginSettings.IsValidActivationMouseButton("Right"), "right activation button is valid");
			AssertEqual(false, PluginSettings.IsValidActivationMouseButton("Left"), "left activation button is not valid");
			AssertEqual(true, PluginSettings.IsValidActivationModifierKey("Shift"), "shift activation modifier is valid");
			var settings = new PluginSettings { ActivationMouseButton = "Left", ActivationModifierKey = "BadValue" };
			settings.Normalize();
			AssertEqual("Right", settings.ActivationMouseButton, "invalid activation button falls back to right");
			AssertEqual("None", settings.ActivationModifierKey, "invalid activation modifier falls back to none");
			Console.WriteLine("All plugin logic tests passed.");
			return 0;
		}

		private static void AssertEqual<T>(T expected, T actual, string name)
		{
			if(Equals(expected, actual))
				return;
			throw new InvalidOperationException($"{name}: expected '{expected}', got '{actual}'.");
		}
	}
}
