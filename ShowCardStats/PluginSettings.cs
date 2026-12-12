using System;
using System.IO;
using System.Threading;
using System.Xml.Serialization;
using Hearthstone_Deck_Tracker;

namespace ShowCardStats
{
	public sealed class PluginSettings
	{
		private const int CurrentSettingsVersion = 1509;
		private const int DeferredSaveDelayMilliseconds = 750;
		public const long MaximumDisplayedStat = 2147483647L;
		private static readonly object SaveSync = new object();
		internal static string? SettingsDirectoryOverride { get; set; }
		private readonly object _deferredSaveSync = new object();
		private Timer? _deferredSaveTimer;
		private PluginSettings? _pendingSaveSnapshot;
		private bool _deferredSavesStopped;
		private bool _loadedFromBackup;
		public const string SeparatorNone = "None";
		public const string SeparatorDot = "Dot";
		public const string SeparatorComma = "Comma";
		public const string SeparatorSpace = "Space";
		public const string StrongestMetricAttack = "Attack";
		public const string StrongestMetricHealth = "Health";
		public const string StrongestMetricCombined = "Combined";

		public int SettingsVersion { get; set; }
		public double Left { get; set; } = 120;
		public double Top { get; set; } = 120;
		public double Opacity { get; set; } = 0.94;
		public double BackgroundOpacity { get; set; } = 0.9;
		public bool BackgroundBehindDetailsOnly { get; set; } = true;
		public double FontSize { get; set; } = 30;
		public double Scale { get; set; } = 1.0;
		public double AutoCloseSeconds { get; set; } = 5;
		public string ActivationMouseButton { get; set; } = "Right";
		public string ActivationModifierKey { get; set; } = "None";
		public string NumberSeparator { get; set; } = SeparatorNone;
		public bool SelectedCardOverlayEnabled { get; set; } = true;
		public bool LockOverlayPositions { get; set; }
		public bool HideCardImage { get; set; }
		public bool StrongestOverlayEnabled { get; set; }
		public string StrongestMetric { get; set; } = StrongestMetricCombined;
		public bool StrongestUpdateDuringCombat { get; set; }
		public double StrongestRefreshSeconds { get; set; } = 10;
		public bool StrongestMinimumEnabled { get; set; }
		public long StrongestMinimumValue { get; set; }
		public double StrongestLeft { get; set; } = 360;
		public double StrongestTop { get; set; } = 120;
		public double StrongestOpacity { get; set; } = 0.94;
		public double StrongestBackgroundOpacity { get; set; } = 0.9;
		public bool StrongestBackgroundBehindDetailsOnly { get; set; } = true;
		public double StrongestScale { get; set; } = 1.0;
		public bool StrongestHideCardImage { get; set; }
		public bool StrongestShowLabel { get; set; } = true;
		public bool StrongestChangeAnimationEnabled { get; set; } = true;

		public void ResetToDefaults()
		{
			var defaults = new PluginSettings();
			SettingsVersion = CurrentSettingsVersion;
			Left = defaults.Left;
			Top = defaults.Top;
			Opacity = defaults.Opacity;
			BackgroundOpacity = defaults.BackgroundOpacity;
			BackgroundBehindDetailsOnly = defaults.BackgroundBehindDetailsOnly;
			FontSize = defaults.FontSize;
			Scale = defaults.Scale;
			AutoCloseSeconds = defaults.AutoCloseSeconds;
			ActivationMouseButton = defaults.ActivationMouseButton;
			ActivationModifierKey = defaults.ActivationModifierKey;
			NumberSeparator = defaults.NumberSeparator;
			SelectedCardOverlayEnabled = defaults.SelectedCardOverlayEnabled;
			LockOverlayPositions = defaults.LockOverlayPositions;
			HideCardImage = defaults.HideCardImage;
			StrongestOverlayEnabled = defaults.StrongestOverlayEnabled;
			StrongestMetric = defaults.StrongestMetric;
			StrongestUpdateDuringCombat = defaults.StrongestUpdateDuringCombat;
			StrongestRefreshSeconds = defaults.StrongestRefreshSeconds;
			StrongestMinimumEnabled = defaults.StrongestMinimumEnabled;
			StrongestMinimumValue = defaults.StrongestMinimumValue;
			StrongestLeft = defaults.StrongestLeft;
			StrongestTop = defaults.StrongestTop;
			StrongestOpacity = defaults.StrongestOpacity;
			StrongestBackgroundOpacity = defaults.StrongestBackgroundOpacity;
			StrongestBackgroundBehindDetailsOnly = defaults.StrongestBackgroundBehindDetailsOnly;
			StrongestScale = defaults.StrongestScale;
			StrongestHideCardImage = defaults.StrongestHideCardImage;
			StrongestShowLabel = defaults.StrongestShowLabel;
			StrongestChangeAnimationEnabled = defaults.StrongestChangeAnimationEnabled;
		}

		public void Normalize()
		{
			if(!IsFinite(Left))
				Left = 120;
			if(!IsFinite(Top))
				Top = 120;
			if(!IsFinite(StrongestLeft))
				StrongestLeft = 360;
			if(!IsFinite(StrongestTop))
				StrongestTop = 120;
			if(!IsFinite(Opacity) || Opacity < 0.35 || Opacity > 1.0)
				Opacity = 0.94;
			if(!IsFinite(BackgroundOpacity) || BackgroundOpacity < 0.0 || BackgroundOpacity > 1.0)
				BackgroundOpacity = 0.9;
			if(!IsFinite(StrongestOpacity) || StrongestOpacity < 0.35 || StrongestOpacity > 1.0)
				StrongestOpacity = 0.94;
			if(!IsFinite(StrongestBackgroundOpacity) || StrongestBackgroundOpacity < 0.0 || StrongestBackgroundOpacity > 1.0)
				StrongestBackgroundOpacity = 0.9;
			if(!IsFinite(FontSize) || FontSize < 18 || FontSize > 72)
				FontSize = 30;
			if(!IsFinite(Scale) || Scale < 0.7 || Scale > 2.0)
				Scale = 1.0;
			if(!IsFinite(StrongestScale) || StrongestScale < 0.7 || StrongestScale > 2.0)
				StrongestScale = 1.0;
			if(!IsFinite(AutoCloseSeconds) || AutoCloseSeconds < 0 || AutoCloseSeconds > 60)
				AutoCloseSeconds = 5;
			if(!IsFinite(StrongestRefreshSeconds) || StrongestRefreshSeconds < 1 || StrongestRefreshSeconds > 60)
				StrongestRefreshSeconds = 10;
			if(StrongestMinimumValue < 0 || StrongestMinimumValue > MaximumDisplayedStat)
				StrongestMinimumValue = 0;
			ActivationMouseButton = CanonicalizeActivationMouseButton(ActivationMouseButton);
			ActivationModifierKey = CanonicalizeActivationModifierKey(ActivationModifierKey);
			NumberSeparator = CanonicalizeNumberSeparator(NumberSeparator);
			StrongestMetric = CanonicalizeStrongestMetric(StrongestMetric);
		}

		private static bool IsFinite(double value)
		{
			return !double.IsNaN(value) && !double.IsInfinity(value);
		}

		public static bool IsValidActivationMouseButton(string? value)
		{
			return string.Equals(value, "Right", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "Middle", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "XButton1", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "XButton2", StringComparison.OrdinalIgnoreCase);
		}

		public static bool IsValidActivationModifierKey(string? value)
		{
			return string.Equals(value, "None", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "Ctrl", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "Shift", StringComparison.OrdinalIgnoreCase)
			       || string.Equals(value, "Alt", StringComparison.OrdinalIgnoreCase);
		}

		private static string CanonicalizeActivationMouseButton(string? value)
		{
			if(string.Equals(value, "Middle", StringComparison.OrdinalIgnoreCase))
				return "Middle";
			if(string.Equals(value, "XButton1", StringComparison.OrdinalIgnoreCase))
				return "XButton1";
			if(string.Equals(value, "XButton2", StringComparison.OrdinalIgnoreCase))
				return "XButton2";
			return "Right";
		}

		private static string CanonicalizeActivationModifierKey(string? value)
		{
			if(string.Equals(value, "Ctrl", StringComparison.OrdinalIgnoreCase))
				return "Ctrl";
			if(string.Equals(value, "Shift", StringComparison.OrdinalIgnoreCase))
				return "Shift";
			if(string.Equals(value, "Alt", StringComparison.OrdinalIgnoreCase))
				return "Alt";
			return "None";
		}

		public static string CanonicalizeNumberSeparator(string? value)
		{
			if(string.Equals(value, SeparatorDot, StringComparison.OrdinalIgnoreCase))
				return SeparatorDot;
			if(string.Equals(value, SeparatorComma, StringComparison.OrdinalIgnoreCase))
				return SeparatorComma;
			if(string.Equals(value, SeparatorSpace, StringComparison.OrdinalIgnoreCase))
				return SeparatorSpace;
			return SeparatorNone;
		}

		public static string CanonicalizeStrongestMetric(string? value)
		{
			if(string.Equals(value, StrongestMetricAttack, StringComparison.OrdinalIgnoreCase))
				return StrongestMetricAttack;
			if(string.Equals(value, StrongestMetricHealth, StringComparison.OrdinalIgnoreCase))
				return StrongestMetricHealth;
			return StrongestMetricCombined;
		}

		public static PluginSettings Load()
		{
			var currentPath = GetSettingsPath();
			if(TryLoad(currentPath, out var settings))
				return settings;
			if(TryLoad(currentPath + ".bak", out settings))
			{
				settings._loadedFromBackup = true;
				Diagnostics.Warn("Loaded settings from backup after the primary settings file could not be read.");
				return settings;
			}

			var legacyPath = GetLegacySettingsPath();
			if(TryLoad(legacyPath, out settings) || TryLoad(legacyPath + ".bak", out settings))
			{
				settings.Save();
				return settings;
			}
			return new PluginSettings { SettingsVersion = CurrentSettingsVersion };
		}

		private static bool TryLoad(string path, out PluginSettings settings)
		{
			settings = new PluginSettings();
			if(!File.Exists(path))
				return false;
			try
			{
				using(var stream = File.OpenRead(path))
					settings = (PluginSettings?)new XmlSerializer(typeof(PluginSettings)).Deserialize(stream) ?? new PluginSettings();
				settings.Migrate();
				settings.Normalize();
				return true;
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Could not load settings from " + Path.GetFileName(path) + ": " + ex);
				return false;
			}
		}

		public void Save()
		{
			lock(_deferredSaveSync)
			{
				_deferredSaveTimer?.Change(Timeout.Infinite, Timeout.Infinite);
				_pendingSaveSnapshot = null;
				SaveSnapshot(CreateSnapshot());
			}
		}

		public void SaveDeferred()
		{
			lock(_deferredSaveSync)
			{
				if(_deferredSavesStopped)
					return;
				_pendingSaveSnapshot = CreateSnapshot();
				if(_deferredSaveTimer == null)
					_deferredSaveTimer = new Timer(DeferredSaveTimerOnTick, null, DeferredSaveDelayMilliseconds, Timeout.Infinite);
				else
					_deferredSaveTimer.Change(DeferredSaveDelayMilliseconds, Timeout.Infinite);
			}
		}

		public void FlushAndStopDeferredSaves()
		{
			lock(_deferredSaveSync)
			{
				_deferredSavesStopped = true;
				_deferredSaveTimer?.Change(Timeout.Infinite, Timeout.Infinite);
				var snapshot = _pendingSaveSnapshot;
				_pendingSaveSnapshot = null;
				if(snapshot != null)
					SaveSnapshot(CreateSnapshot());
				_deferredSaveTimer?.Dispose();
				_deferredSaveTimer = null;
			}
		}

		private void DeferredSaveTimerOnTick(object? state)
		{
			lock(_deferredSaveSync)
			{
				if(_deferredSavesStopped)
					return;
				var snapshot = _pendingSaveSnapshot;
				_pendingSaveSnapshot = null;
				if(snapshot != null)
					SaveSnapshot(snapshot);
			}
		}

		private PluginSettings CreateSnapshot()
		{
			Normalize();
			return new PluginSettings
			{
				SettingsVersion = CurrentSettingsVersion,
				Left = Left,
				Top = Top,
				Opacity = Opacity,
				BackgroundOpacity = BackgroundOpacity,
				BackgroundBehindDetailsOnly = BackgroundBehindDetailsOnly,
				FontSize = FontSize,
				Scale = Scale,
				AutoCloseSeconds = AutoCloseSeconds,
				ActivationMouseButton = ActivationMouseButton,
				ActivationModifierKey = ActivationModifierKey,
				NumberSeparator = NumberSeparator,
				SelectedCardOverlayEnabled = SelectedCardOverlayEnabled,
				LockOverlayPositions = LockOverlayPositions,
				HideCardImage = HideCardImage,
				StrongestOverlayEnabled = StrongestOverlayEnabled,
				StrongestMetric = StrongestMetric,
				StrongestUpdateDuringCombat = StrongestUpdateDuringCombat,
				StrongestRefreshSeconds = StrongestRefreshSeconds,
				StrongestMinimumEnabled = StrongestMinimumEnabled,
				StrongestMinimumValue = StrongestMinimumValue,
				StrongestLeft = StrongestLeft,
				StrongestTop = StrongestTop,
				StrongestOpacity = StrongestOpacity,
				StrongestBackgroundOpacity = StrongestBackgroundOpacity,
				StrongestBackgroundBehindDetailsOnly = StrongestBackgroundBehindDetailsOnly,
				StrongestScale = StrongestScale,
				StrongestHideCardImage = StrongestHideCardImage,
				StrongestShowLabel = StrongestShowLabel,
				StrongestChangeAnimationEnabled = StrongestChangeAnimationEnabled,
			};
		}

		private void SaveSnapshot(PluginSettings snapshot)
		{
			var path = GetSettingsPath();
			string? tempPath = null;
			try
			{
				var dir = Path.GetDirectoryName(path);
				if(!string.IsNullOrEmpty(dir))
					Directory.CreateDirectory(dir);
				lock(SaveSync)
				{
					tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
					using(var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
					{
						new XmlSerializer(typeof(PluginSettings)).Serialize(stream, snapshot);
						stream.Flush(flushToDisk: true);
					}

					if(File.Exists(path))
					{
						// Never rotate an unreadable primary over the backup we just recovered.
						var backupPath = _loadedFromBackup ? null : path + ".bak";
						File.Replace(tempPath, path, backupPath, ignoreMetadataErrors: true);
					}
					else
						File.Move(tempPath, path);
					_loadedFromBackup = false;
					tempPath = null;
				}
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Could not save settings: " + ex);
			}
			finally
			{
				if(tempPath != null)
				{
					try
					{
						if(File.Exists(tempPath))
							File.Delete(tempPath);
					}
					catch(Exception ex)
					{
						Diagnostics.Warn("Could not remove temporary settings file: " + ex.Message);
					}
				}
			}
		}

		public static string GetSettingsPath()
		{
			return Path.Combine(GetSettingsRootDirectory(), "ShowCardStats", "settings.xml");
		}

		private static string GetLegacySettingsPath()
		{
			return Path.Combine(GetSettingsRootDirectory(), "HDT_ShowMaxStats", "settings.xml");
		}

		private static string GetSettingsRootDirectory()
		{
			if(!string.IsNullOrEmpty(SettingsDirectoryOverride))
				return SettingsDirectoryOverride!;
			var root = Config.Instance.ConfigDir;
			if(string.IsNullOrEmpty(root))
				root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HearthstoneDeckTracker") + "\\";
			return root;
		}

		private void Migrate()
		{
			if(SettingsVersion == 0 && AutoCloseSeconds <= 0)
				AutoCloseSeconds = 5;
			if(SettingsVersion < 1502)
			{
				StrongestOpacity = Opacity;
				StrongestBackgroundOpacity = BackgroundOpacity;
				StrongestScale = Scale;
				StrongestHideCardImage = HideCardImage;
			}
			SettingsVersion = CurrentSettingsVersion;
		}
	}
}
