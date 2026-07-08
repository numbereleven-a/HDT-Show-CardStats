using System;
using System.IO;
using System.Xml.Serialization;
using Hearthstone_Deck_Tracker;

namespace ShowCardStats
{
	public sealed class PluginSettings
	{
		private const int CurrentSettingsVersion = 1000;

		public int SettingsVersion { get; set; }
		public double Left { get; set; } = 120;
		public double Top { get; set; } = 120;
		public double Opacity { get; set; } = 0.94;
		public double BackgroundOpacity { get; set; } = 0.9;
		public double FontSize { get; set; } = 30;
		public double Scale { get; set; } = 1.0;
		public double AutoCloseSeconds { get; set; } = 5;
		public bool UseThousandsSeparators { get; set; }

		public void Normalize()
		{
			if(Opacity < 0.35 || Opacity > 1.0)
				Opacity = 0.94;
			if(BackgroundOpacity < 0.0 || BackgroundOpacity > 1.0)
				BackgroundOpacity = 0.9;
			if(FontSize < 18 || FontSize > 72)
				FontSize = 30;
			if(Scale < 0.7 || Scale > 2.0)
				Scale = 1.0;
			if(AutoCloseSeconds < 0 || AutoCloseSeconds > 60)
				AutoCloseSeconds = 0;
		}

		public static PluginSettings Load()
		{
			var path = GetSettingsPath();
			if(!File.Exists(path))
			{
				var legacyPath = GetLegacySettingsPath();
				if(File.Exists(legacyPath))
					path = legacyPath;
				else
					return new PluginSettings { SettingsVersion = CurrentSettingsVersion };
			}

			try
			{
				using(var stream = File.OpenRead(path))
				{
					var settings = (PluginSettings?)new XmlSerializer(typeof(PluginSettings)).Deserialize(stream) ?? new PluginSettings();
					settings.Migrate();
					settings.Normalize();
					if(!string.Equals(path, GetSettingsPath(), StringComparison.OrdinalIgnoreCase))
						settings.Save();
					return settings;
				}
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Could not load settings: " + ex.Message);
				return new PluginSettings();
			}
		}

		public void Save()
		{
			var path = GetSettingsPath();
			try
			{
				SettingsVersion = CurrentSettingsVersion;
				var dir = Path.GetDirectoryName(path);
				if(!string.IsNullOrEmpty(dir))
					Directory.CreateDirectory(dir);
				using(var stream = File.Create(path))
				{
					new XmlSerializer(typeof(PluginSettings)).Serialize(stream, this);
				}
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Could not save settings: " + ex.Message);
			}
		}

		public static string GetSettingsPath()
		{
			var root = Config.Instance.ConfigDir;
			if(string.IsNullOrEmpty(root))
				root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HearthstoneDeckTracker") + "\\";
			return Path.Combine(root, "ShowCardStats", "settings.xml");
		}

		private static string GetLegacySettingsPath()
		{
			var root = Config.Instance.ConfigDir;
			if(string.IsNullOrEmpty(root))
				root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HearthstoneDeckTracker") + "\\";
			return Path.Combine(root, "HDT_ShowMaxStats", "settings.xml");
		}

		private void Migrate()
		{
			if(SettingsVersion == 0 && AutoCloseSeconds <= 0)
				AutoCloseSeconds = 5;
			SettingsVersion = CurrentSettingsVersion;
		}
	}
}
