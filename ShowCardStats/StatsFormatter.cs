using System.Globalization;

namespace ShowCardStats
{
	public static class StatsFormatter
	{
		public const long MaxDisplayValue = 2147483647L;
		private static readonly NumberFormatInfo DotFormat = CreateNumberFormat(".");
		private static readonly NumberFormatInfo CommaFormat = CreateNumberFormat(",");
		private static readonly NumberFormatInfo SpaceFormat = CreateNumberFormat(" ");

		public static long Clamp(long value)
		{
			if(value < 0)
				return 0;
			if(value > MaxDisplayValue)
				return MaxDisplayValue;
			return value;
		}

		public static string Format(long value, string? separator)
		{
			var clamped = Clamp(value);
			return PluginSettings.CanonicalizeNumberSeparator(separator) switch
			{
				PluginSettings.SeparatorDot => clamped.ToString("#,0", DotFormat),
				PluginSettings.SeparatorComma => clamped.ToString("#,0", CommaFormat),
				PluginSettings.SeparatorSpace => clamped.ToString("#,0", SpaceFormat),
				_ => clamped.ToString(CultureInfo.InvariantCulture),
			};
		}

		private static NumberFormatInfo CreateNumberFormat(string separator)
		{
			return new NumberFormatInfo { NumberGroupSeparator = separator, NumberGroupSizes = new[] { 3 } };
		}
	}
}
