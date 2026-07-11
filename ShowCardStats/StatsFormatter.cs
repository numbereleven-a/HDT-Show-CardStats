using System.Globalization;

namespace ShowCardStats
{
	public static class StatsFormatter
	{
		public const long MaxDisplayValue = 2147483647L;
		private static readonly NumberFormatInfo DisplayNumberFormat = new NumberFormatInfo
		{
			NumberGroupSeparator = ".",
			NumberGroupSizes = new[] { 3 },
		};

		public static long Clamp(long value)
		{
			if(value < 0)
				return 0;
			if(value > MaxDisplayValue)
				return MaxDisplayValue;
			return value;
		}

		public static string Format(long value)
		{
			var clamped = Clamp(value);
			return clamped.ToString("#,0", DisplayNumberFormat);
		}
	}
}
