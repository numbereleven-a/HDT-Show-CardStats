using System;

namespace ShowCardStats
{
	public static class PluginVersion
	{
		public static Version FromAssemblyVersion(Version? version)
		{
			if(version == null)
				return new Version(0, 0);
			if(version.Revision > 0)
				return version;
			if(version.Build > 0)
				return new Version(version.Major, version.Minor, version.Build);
			return new Version(version.Major, version.Minor);
		}
	}
}
