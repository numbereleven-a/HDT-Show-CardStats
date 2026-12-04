using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Xml.Serialization;
using ShowCardStats;

namespace ShowCardStats.Tests
{
	internal static class Program
	{
		[STAThread]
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
			AssertEqual(PluginSettings.StrongestMetricCombined, new PluginSettings().StrongestMetric, "strongest metric defaults to combined");
			AssertEqual(false, new PluginSettings().StrongestOverlayEnabled, "strongest overlay defaults to disabled");
			AssertEqual(true, new PluginSettings().SelectedCardOverlayEnabled, "selected card overlay defaults to enabled");
			AssertEqual(false, new PluginSettings().LockOverlayPositions, "overlay positions default to unlocked");
			AssertEqual(false, new PluginSettings().StrongestUpdateDuringCombat, "combat updates default to disabled");
			AssertEqual(10d, new PluginSettings().StrongestRefreshSeconds, "MVP refresh interval defaults to ten seconds");
			AssertEqual(false, new PluginSettings().StrongestMinimumEnabled, "MVP threshold defaults to disabled");
			AssertEqual(0L, new PluginSettings().StrongestMinimumValue, "MVP threshold defaults to zero");
			AssertEqual(true, new PluginSettings().StrongestShowLabel, "MVP label defaults to visible");
			AssertEqual(true, new PluginSettings().StrongestChangeAnimationEnabled, "MVP change animation defaults to enabled");
			AssertEqual(true, new PluginSettings().BackgroundBehindDetailsOnly, "selected card background defaults to details only");
			AssertEqual(true, new PluginSettings().StrongestBackgroundBehindDetailsOnly, "MVP background defaults to details only");
			AssertEqual("2.1", PluginVersion.FromAssemblyVersion(new Version(2, 1, 0, 0)).ToString(), "plugin version omits trailing assembly zeros");
			AssertEqual("2.1.3", PluginVersion.FromAssemblyVersion(new Version(2, 1, 3, 0)).ToString(), "plugin version preserves patch releases");
			AssertEqual(true, ReleaseVersion.TryParseTag("v2.8", out var release28, out var release28Display), "two-part release tag parses");
			AssertEqual("2.8", release28Display, "release display omits v prefix");
			AssertEqual(new Version(2, 8, 0, 0), release28, "missing release components normalize to zero");
			AssertEqual(true, ReleaseVersion.TryParseTag("2.8.1.0", out var release281, out _), "four-part release tag parses");
			AssertEqual(true, ReleaseVersion.IsNewer(release281, release28), "patch release is newer");
			AssertEqual(false, ReleaseVersion.IsNewer(new Version(2, 8), new Version(2, 8, 0, 0)), "equivalent release versions compare equally");
			AssertEqual(true, ReleaseVersion.TryParseTag("v2.8.1-beta.1", out var prereleaseCore, out var prereleaseDisplay), "release tag suffix parses");
			AssertEqual(new Version(2, 8, 1, 0), prereleaseCore, "release suffix does not affect stable core comparison");
			AssertEqual("2.8.1-beta.1", prereleaseDisplay, "release suffix is preserved for display");
			AssertEqual(false, ReleaseVersion.TryParseTag("release-2.8", out _, out _), "unsupported release tag is rejected");
			AssertEqual(PluginSettings.StrongestMetricAttack, PluginSettings.CanonicalizeStrongestMetric("attack"), "attack metric casing is canonicalized");
			AssertEqual(PluginSettings.StrongestMetricHealth, PluginSettings.CanonicalizeStrongestMetric("HEALTH"), "health metric casing is canonicalized");
			AssertEqual(PluginSettings.StrongestMetricCombined, PluginSettings.CanonicalizeStrongestMetric("invalid"), "invalid metric falls back to combined");
			var candidates = new[]
			{
				new MinionStatsCandidate(10, 100),
				new MinionStatsCandidate(50, 20),
				new MinionStatsCandidate(30, 80),
			};
			AssertEqual(1, StrongestMinionSelector.SelectIndex(candidates, PluginSettings.StrongestMetricAttack), "highest attack is selected");
			AssertEqual(0, StrongestMinionSelector.SelectIndex(candidates, PluginSettings.StrongestMetricHealth), "highest health is selected");
			AssertEqual(0, StrongestMinionSelector.SelectIndex(candidates, PluginSettings.StrongestMetricCombined), "leftmost combined tie is selected");
			AssertEqual(0, StrongestMinionSelector.SelectIndex(new[]
			{
				new MinionStatsCandidate(20, 20),
				new MinionStatsCandidate(20, 20),
			}, PluginSettings.StrongestMetricAttack), "leftmost exact tie is selected");
			AssertEqual(1, StrongestMinionSelector.SelectIndex(new[]
			{
				new MinionStatsCandidate(-10, 5),
				new MinionStatsCandidate(0, 6),
			}, PluginSettings.StrongestMetricCombined), "negative stats do not reduce below zero");
			AssertEqual(0, StrongestMinionSelector.SelectIndex(new[]
			{
				new MinionStatsCandidate(long.MaxValue, 1),
				new MinionStatsCandidate(long.MaxValue - 1, 0),
			}, PluginSettings.StrongestMetricCombined), "combined score does not overflow");
			AssertEqual(-1, StrongestMinionSelector.SelectIndex(Array.Empty<MinionStatsCandidate>(), PluginSettings.StrongestMetricCombined), "empty board has no selection");
			AssertEqual(true, StrongestRefreshPolicy.CanRefreshAutomatically(true, true, false, false, false), "shopping phase allows automatic refresh");
			AssertEqual(false, StrongestRefreshPolicy.CanRefreshAutomatically(true, true, false, true, false), "combat blocks automatic refresh by default");
			AssertEqual(true, StrongestRefreshPolicy.CanRefreshAutomatically(true, true, false, true, true), "combat setting allows automatic refresh");
			AssertEqual(false, StrongestRefreshPolicy.CanRefreshAutomatically(false, true, false, false, true), "disabled overlay blocks automatic refresh");
			AssertEqual(false, StrongestRefreshPolicy.CanRefreshAutomatically(true, false, false, false, true), "non-battlegrounds mode blocks automatic refresh");
			AssertEqual(false, StrongestRefreshPolicy.CanRefreshAutomatically(true, true, true, false, true), "menu blocks automatic refresh");
			AssertEqual(true, StrongestRefreshPolicy.ShouldScheduleInitialRefresh(false, false, false, false, true, true), "enabling MVP schedules an initial refresh");
			AssertEqual(false, StrongestRefreshPolicy.ShouldScheduleInitialRefresh(false, false, false, false, true, false), "disabling MVP does not schedule a refresh");
			AssertEqual(false, StrongestRefreshPolicy.ShouldScheduleInitialRefresh(false, false, false, false, false, true), "unchanged MVP settings do not schedule a refresh");
			AssertEqual(true, StrongestRefreshPolicy.ShouldScheduleInitialRefresh(true, false, false, false, false, true), "forced MVP refresh is scheduled");
			AssertEqual(false, OverlayVisibilityPolicy.CanShow(false, false, true), "missing Hearthstone window hides overlays");
			AssertEqual(false, OverlayVisibilityPolicy.CanShow(true, true, false), "minimized Hearthstone always hides overlays");
			AssertEqual(false, OverlayVisibilityPolicy.CanShow(true, false, false), "inactive Hearthstone always hides overlays");
			AssertEqual(true, OverlayVisibilityPolicy.CanShow(true, false, true), "foreground Hearthstone shows overlays");
			var monitorWorkAreas = new[]
			{
				new Rect(0, 0, 1920, 1080),
				new Rect(-1920, -1080, 1920, 1080),
			};
			var recoveredOverlayPosition = OverlayPositionPolicy.EnsureVisible(
				new Rect(-1000, 500, 170, 320),
				monitorWorkAreas,
				24);
			AssertEqual(new Point(-1000, -320), recoveredOverlayPosition, "overlay in a monitor gap is moved to the nearest screen");
			AssertEqual(
				true,
				OverlayPositionPolicy.HasMinimumVisibleArea(
					new Rect(recoveredOverlayPosition.X, recoveredOverlayPosition.Y, 170, 320),
					monitorWorkAreas[1],
					24),
				"recovered overlay remains reachable");
			var partiallyVisibleOverlayPosition = OverlayPositionPolicy.EnsureVisible(
				new Rect(1890, 500, 170, 320),
				monitorWorkAreas,
				24);
			AssertEqual(new Point(1890, 500), partiallyVisibleOverlayPosition, "reachable partially visible overlay keeps its position");
			var legacySettingsXml = "<PluginSettings><HideOverlaysWhenHearthstoneInactive>false</HideOverlaysWhenHearthstoneInactive><Left>240</Left></PluginSettings>";
			using(var legacySettingsReader = new StringReader(legacySettingsXml))
			{
				var legacySettings = (PluginSettings?)new XmlSerializer(typeof(PluginSettings)).Deserialize(legacySettingsReader);
				AssertEqual(240d, legacySettings?.Left ?? 0, "settings containing the removed inactive-overlay option still load");
			}
			AssertEqual(false, StrongestThresholdPolicy.IsExceeded(100, 50, PluginSettings.StrongestMetricAttack, 100), "attack must strictly exceed threshold");
			AssertEqual(true, StrongestThresholdPolicy.IsExceeded(101, 50, PluginSettings.StrongestMetricAttack, 100), "attack above threshold passes");
			AssertEqual(true, StrongestThresholdPolicy.IsExceeded(101, 50, "attack", 100), "lowercase attack metric is canonicalized");
			AssertEqual(false, StrongestThresholdPolicy.IsExceeded(101, 50, "HEALTH", 100), "uppercase health metric is canonicalized");
			AssertEqual(true, StrongestThresholdPolicy.IsExceeded(10, 101, PluginSettings.StrongestMetricHealth, 100), "health above threshold passes");
			AssertEqual(true, StrongestThresholdPolicy.IsExceeded(60, 41, PluginSettings.StrongestMetricCombined, 100), "combined score above threshold passes");
			AssertEqual(false, StrongestThresholdPolicy.IsExceeded(60, 40, PluginSettings.StrongestMetricCombined, 100), "combined score equal to threshold is hidden");
			AssertEqual(true, StrongestThresholdPolicy.IsExceeded(long.MaxValue, long.MaxValue, PluginSettings.StrongestMetricCombined, PluginSettings.MaximumDisplayedStat), "combined threshold score clamps each stat without overflow");
			AssertEqual(false, StrongestThresholdPolicy.IsExceeded(long.MaxValue, 0, PluginSettings.StrongestMetricAttack, PluginSettings.MaximumDisplayedStat), "attack threshold uses the displayed maximum");
			AssertEqual(false, StrongestChangeDetector.HasChanged("CARD_1", 10, 20, "CARD_1", 10, 20), "unchanged MVP snapshot does not animate");
			AssertEqual(true, StrongestChangeDetector.HasChanged("CARD_1", 10, 20, "CARD_2", 10, 20), "MVP card change animates");
			AssertEqual(true, StrongestChangeDetector.HasChanged("CARD_1", 10, 20, "CARD_1", 11, 20), "MVP stat change animates");
			AssertEqual(false, StrongestChangeDetector.HasChanged("CARD_1", long.MaxValue, 20, "CARD_1", PluginSettings.MaximumDisplayedStat, 20), "changes above the displayed maximum do not animate");
			var rememberedMvp = new MinionStatsCandidate(100, 100);
			AssertEqual(false, MvpCombatMemory.ShouldReplace(rememberedMvp, new MinionStatsCandidate(100, 20), PluginSettings.StrongestMetricCombined), "combat damage does not replace remembered MVP");
			AssertEqual(true, MvpCombatMemory.ShouldReplace(rememberedMvp, new MinionStatsCandidate(150, 100), PluginSettings.StrongestMetricCombined), "stronger combat snapshot replaces remembered MVP");
			AssertEqual(false, MvpCombatMemory.ShouldReplace(rememberedMvp, new MinionStatsCandidate(90, 100), PluginSettings.StrongestMetricAttack), "lower attack does not replace remembered MVP");
			var migratedSettings = new PluginSettings
			{
				SettingsVersion = 1501,
				Opacity = 0.77,
				BackgroundOpacity = 0.42,
				Scale = 1.35,
				HideCardImage = true,
			};
			typeof(PluginSettings).GetMethod("Migrate", BindingFlags.Instance | BindingFlags.NonPublic)!
				.Invoke(migratedSettings, null);
			AssertEqual(0.77d, migratedSettings.StrongestOpacity, "MVP opacity migrates from General");
			AssertEqual(0.42d, migratedSettings.StrongestBackgroundOpacity, "MVP background opacity migrates from General");
			AssertEqual(1.35d, migratedSettings.StrongestScale, "MVP scale migrates from General");
			AssertEqual(true, migratedSettings.StrongestHideCardImage, "MVP image visibility migrates from General");
			var invalidNumericSettings = new PluginSettings
			{
				Left = double.NaN,
				Top = double.PositiveInfinity,
				Opacity = double.NaN,
				BackgroundOpacity = double.NegativeInfinity,
				FontSize = double.NaN,
				Scale = double.NaN,
				AutoCloseSeconds = double.NaN,
				StrongestLeft = double.NaN,
				StrongestTop = double.NegativeInfinity,
				StrongestOpacity = double.NaN,
				StrongestBackgroundOpacity = double.PositiveInfinity,
				StrongestScale = double.NegativeInfinity,
				StrongestRefreshSeconds = double.NaN,
				StrongestMinimumValue = long.MaxValue,
			};
			invalidNumericSettings.Normalize();
			AssertEqual(120d, invalidNumericSettings.Left, "invalid left position falls back");
			AssertEqual(120d, invalidNumericSettings.Top, "invalid top position falls back");
			AssertEqual(0.94d, invalidNumericSettings.Opacity, "invalid opacity falls back");
			AssertEqual(0.9d, invalidNumericSettings.BackgroundOpacity, "invalid background opacity falls back");
			AssertEqual(30d, invalidNumericSettings.FontSize, "invalid font size falls back");
			AssertEqual(1d, invalidNumericSettings.Scale, "invalid scale falls back");
			AssertEqual(5d, invalidNumericSettings.AutoCloseSeconds, "invalid auto close falls back");
			AssertEqual(360d, invalidNumericSettings.StrongestLeft, "invalid strongest left position falls back");
			AssertEqual(120d, invalidNumericSettings.StrongestTop, "invalid strongest top position falls back");
			AssertEqual(0.94d, invalidNumericSettings.StrongestOpacity, "invalid MVP opacity falls back");
			AssertEqual(0.9d, invalidNumericSettings.StrongestBackgroundOpacity, "invalid MVP background opacity falls back");
			AssertEqual(1d, invalidNumericSettings.StrongestScale, "invalid MVP scale falls back");
			AssertEqual(10d, invalidNumericSettings.StrongestRefreshSeconds, "invalid MVP refresh interval falls back");
			AssertEqual(0L, invalidNumericSettings.StrongestMinimumValue, "invalid MVP threshold falls back");
			var shortRefreshSettings = new PluginSettings { StrongestRefreshSeconds = 1 };
			shortRefreshSettings.Normalize();
			AssertEqual(1d, shortRefreshSettings.StrongestRefreshSeconds, "one-second MVP refresh interval remains valid");
			var resetSettings = new PluginSettings
			{
				SelectedCardOverlayEnabled = false,
				LockOverlayPositions = true,
				StrongestOverlayEnabled = true,
				StrongestChangeAnimationEnabled = false,
				StrongestMinimumEnabled = true,
				StrongestMinimumValue = 500,
				BackgroundBehindDetailsOnly = true,
				StrongestBackgroundBehindDetailsOnly = true,
				Left = 999,
				StrongestLeft = 888,
			};
			resetSettings.ResetToDefaults();
			AssertEqual(true, resetSettings.SelectedCardOverlayEnabled, "reset enables selected card overlay");
			AssertEqual(false, resetSettings.LockOverlayPositions, "reset unlocks overlay positions");
			AssertEqual(false, resetSettings.StrongestOverlayEnabled, "reset disables MVP overlay");
			AssertEqual(true, resetSettings.StrongestChangeAnimationEnabled, "reset enables MVP change animation");
			AssertEqual(false, resetSettings.StrongestMinimumEnabled, "reset disables MVP threshold");
			AssertEqual(true, resetSettings.BackgroundBehindDetailsOnly, "reset restores selected card details-only background");
			AssertEqual(true, resetSettings.StrongestBackgroundBehindDetailsOnly, "reset restores MVP details-only background");
			AssertEqual(120d, resetSettings.Left, "reset restores selected overlay position");
			AssertEqual(360d, resetSettings.StrongestLeft, "reset restores MVP overlay position");
			ReviewRegressionTests.Run();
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
