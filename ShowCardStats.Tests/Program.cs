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
			AssertEqual("999", StatsFormatter.Format(999, PluginSettings.SeparatorNone), "three-digit formatting");
			AssertEqual("2147483647", StatsFormatter.Format(9999999999L, PluginSettings.SeparatorNone), "joined max formatting");
			AssertEqual("2.147.483.647", StatsFormatter.Format(9999999999L, PluginSettings.SeparatorDot), "dot max formatting");
			AssertEqual("2,147,483,647", StatsFormatter.Format(9999999999L, PluginSettings.SeparatorComma), "comma max formatting");
			AssertEqual("2 147 483 647", StatsFormatter.Format(9999999999L, PluginSettings.SeparatorSpace), "space max formatting");
			AssertEqual("0", StatsFormatter.Format(-50, PluginSettings.SeparatorNone), "negative formatting");
			AssertEqual(true, PluginSettings.IsValidActivationMouseButton("Right"), "right activation button is valid");
			AssertEqual(false, PluginSettings.IsValidActivationMouseButton("Left"), "left activation button is not valid");
			AssertEqual(true, PluginSettings.IsValidActivationModifierKey("Shift"), "shift activation modifier is valid");
			var settings = new PluginSettings { ActivationMouseButton = "Left", ActivationModifierKey = "BadValue" };
			settings.Normalize();
			AssertEqual("Right", settings.ActivationMouseButton, "invalid activation button falls back to right");
			AssertEqual("None", settings.ActivationModifierKey, "invalid activation modifier falls back to none");
			var lowercaseSettings = new PluginSettings { ActivationMouseButton = "middle", ActivationModifierKey = "ctrl" };
			lowercaseSettings.Normalize();
			AssertEqual("Middle", lowercaseSettings.ActivationMouseButton, "activation button casing is canonicalized");
			AssertEqual("Ctrl", lowercaseSettings.ActivationModifierKey, "activation modifier casing is canonicalized");
			AssertEqual(PluginSettings.SeparatorNone, new PluginSettings().NumberSeparator, "number separator defaults to none");
			var separatorSettings = new PluginSettings { NumberSeparator = "comma" };
			separatorSettings.Normalize();
			AssertEqual(PluginSettings.SeparatorComma, separatorSettings.NumberSeparator, "number separator casing is canonicalized");
			separatorSettings.NumberSeparator = "invalid";
			separatorSettings.Normalize();
			AssertEqual(PluginSettings.SeparatorNone, separatorSettings.NumberSeparator, "invalid number separator falls back to none");
			var invalidNumericSettings = new PluginSettings
			{
				Left = double.NaN,
				Top = double.PositiveInfinity,
				Opacity = double.NaN,
				BackgroundOpacity = double.NegativeInfinity,
				FontSize = double.NaN,
				Scale = double.NaN,
				AutoCloseSeconds = double.NaN,
			};
			invalidNumericSettings.Normalize();
			AssertEqual(120d, invalidNumericSettings.Left, "invalid left position falls back");
			AssertEqual(120d, invalidNumericSettings.Top, "invalid top position falls back");
			AssertEqual(0.94d, invalidNumericSettings.Opacity, "invalid opacity falls back");
			AssertEqual(0.9d, invalidNumericSettings.BackgroundOpacity, "invalid background opacity falls back");
			AssertEqual(30d, invalidNumericSettings.FontSize, "invalid font size falls back");
			AssertEqual(1d, invalidNumericSettings.Scale, "invalid scale falls back");
			AssertEqual(0d, invalidNumericSettings.AutoCloseSeconds, "invalid auto close falls back");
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
