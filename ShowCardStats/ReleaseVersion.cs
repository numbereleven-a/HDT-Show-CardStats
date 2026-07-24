using System;
using System.Globalization;
using System.Linq;

namespace ShowCardStats
{
	public static class ReleaseVersion
	{
		public static bool TryParseTag(string? tag, out Version version, out string display)
		{
			version = new Version(0, 0);
			display = string.Empty;
			var normalized = (tag ?? string.Empty).Trim();
			if(normalized.StartsWith("v", StringComparison.OrdinalIgnoreCase))
				normalized = normalized.Substring(1);
			if(string.IsNullOrWhiteSpace(normalized))
				return false;

			display = normalized;
			var suffixIndex = normalized.IndexOfAny(new[] { '-', '+' });
			var core = suffixIndex >= 0 ? normalized.Substring(0, suffixIndex) : normalized;
			var parts = core.Split('.');
			if(parts.Length < 2 || parts.Length > 4)
				return false;

			var values = new int[4];
			for(var index = 0; index < parts.Length; index++)
			{
				if(parts[index].Length == 0
				   || parts[index].Any(character => !char.IsDigit(character))
				   || !int.TryParse(parts[index], NumberStyles.None, CultureInfo.InvariantCulture, out values[index]))
					return false;
			}

			version = new Version(values[0], values[1], values[2], values[3]);
			return true;
		}

		public static bool IsNewer(Version available, Version installed)
		{
			return Normalize(available).CompareTo(Normalize(installed)) > 0;
		}

		private static Version Normalize(Version version)
		{
			return new Version(
				Math.Max(0, version.Major),
				Math.Max(0, version.Minor),
				Math.Max(0, version.Build),
				Math.Max(0, version.Revision));
		}
	}
}
