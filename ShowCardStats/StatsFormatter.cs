using System.Globalization;

namespace ShowCardStats
{
	public static class StatsFormatter
	{
		public const long MaxDisplayValue = 2147483647L;

		public static long Clamp(long value)
		{
			if(value < 0)
				return 0;
			if(value > MaxDisplayValue)
				return MaxDisplayValue;
			return value;
		}

		public static string Format(long value, bool useThousandsSeparators)
		{
			var clamped = Clamp(value);
			return useThousandsSeparators
				? clamped.ToString("N0", CultureInfo.InvariantCulture)
				: clamped.ToString(CultureInfo.InvariantCulture);
		}
	}
}
