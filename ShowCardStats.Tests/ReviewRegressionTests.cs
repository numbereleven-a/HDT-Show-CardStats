using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Threading;

namespace ShowCardStats.Tests
{
	internal static class ReviewRegressionTests
	{
		public static void Run()
		{
			var referenceDirectory = Environment.GetEnvironmentVariable("HDT_TEST_PATH");
			if(string.IsNullOrEmpty(referenceDirectory))
				throw new InvalidOperationException("Set HDT_TEST_PATH to the HDT runtime directory for plugin state tests.");
			ResolveEventHandler resolve = (_, args) =>
			{
				var name = new AssemblyName(args.Name).Name;
				foreach(var extension in new[] { ".dll", ".exe" })
				{
					var path = Path.Combine(referenceDirectory, name + extension);
					if(File.Exists(path))
						return Assembly.LoadFrom(path);
				}
				return null;
			};
			AppDomain.CurrentDomain.AssemblyResolve += resolve;
			try
			{
				var failures = 0;
				foreach(var test in new Action[]
				{
					StandaloneInteraction,
					CombatBoundary,
					ToggleOverlayHidesInactiveState,
					DisabledUnloadDoesNotOverwriteSettings,
					LifecycleSmoke,
					ImageRequestCancellation,
				})
				{
					try { test(); Console.WriteLine("PASS " + test.Method.Name); }
					catch(Exception ex) { failures++; Console.WriteLine("FAIL " + test.Method.Name + ": " + ex.GetBaseException().Message); }
				}
				if(failures != 0)
					throw new InvalidOperationException("Plugin state regression failures: " + failures);
			}
			finally { AppDomain.CurrentDomain.AssemblyResolve -= resolve; }
		}

		private static object NewPlugin() => Activator.CreateInstance(typeof(StatsFormatter).Assembly.GetType("ShowCardStats.Plugin", true)!)!;
		private static object? Get(object plugin, string name) => plugin.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(plugin);
		private static void Set(object plugin, string name, object? value) => plugin.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(plugin, value);
		private static object? Call(object plugin, string name, params object[] args) => plugin.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(plugin, args);
		private static void Require(bool condition, string message) { if(!condition) throw new InvalidOperationException(message); }

		private static void WithIsolatedSettingsDirectory(Action<string> action)
		{
			var tempDir = Path.Combine(Path.GetTempPath(), "ShowCardStats.Tests." + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempDir);
			var overrideProperty = typeof(PluginSettings).GetProperty("SettingsDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic)!;
			overrideProperty.SetValue(null, tempDir);
			try { action(tempDir); }
			finally
			{
				overrideProperty.SetValue(null, null);
				try { Directory.Delete(tempDir, recursive: true); } catch { }
			}
		}

		private static void StandaloneInteraction()
		{
			var plugin = NewPlugin();
			Set(plugin, "_uiDispatcher", Dispatcher.CurrentDispatcher);
			var settings = (PluginSettings)Get(plugin, "_settings")!;
			settings.SelectedCardOverlayEnabled = false;
			settings.StrongestOverlayEnabled = true;
			try
			{
				Call(plugin, "BeginOverlayShortcutInteraction");
				// OnUpdate requests no selected-card polling in standalone MVP mode.
				Call(plugin, "SetActivationPolling", false);
				Require(Get(plugin, "_activationTimer") != null, "MVP interaction has no release polling when Selected is disabled");
				Set(plugin, "_loaded", true);
				Call(plugin, "ActivationTimerOnTickCore");
				Require(!(bool)Get(plugin, "_overlayShortcutInProgress")!, "Released shortcut remains active");
				Call(plugin, "SetActivationPolling", false);
				Require(Get(plugin, "_activationTimer") == null, "Standalone release polling did not stop");
				settings.SelectedCardOverlayEnabled = true;
				Call(plugin, "BeginOverlayShortcutInteraction");
				settings.SelectedCardOverlayEnabled = false;
				Call(plugin, "SetActivationPolling", false);
				Require(Get(plugin, "_activationTimer") != null, "Disabling Selected stranded an active MVP shortcut");
				Call(plugin, "ActivationTimerOnTickCore");
				Require(!(bool)Get(plugin, "_overlayShortcutInProgress")!, "Release after disabling Selected was ignored");
				Call(plugin, "BeginOverlayShortcutInteraction");
				Call(plugin, "HideOverlayForInactiveHearthstone", true);
				Require(!(bool)Get(plugin, "_overlayShortcutInProgress")!, "Minimize did not clear shortcut state");
				Call(plugin, "BeginOverlayShortcutInteraction");
				Call(plugin, "HideAllOverlays");
				Require(!(bool)Get(plugin, "_overlayShortcutInProgress")!, "Leaving the match did not clear shortcut state");
			}
			finally { Call(plugin, "StopActivationPolling"); }
		}

		private static object Stats(string id, long attack) => Activator.CreateInstance(
			typeof(StatsFormatter).Assembly.GetType("ShowCardStats.ResolvedStats", true)!, new object?[] { id, null, attack, 100L, false })!;

		private static void ToggleOverlayHidesInactiveState()
		{
			var plugin = NewPlugin();
			Set(plugin, "_uiDispatcher", Dispatcher.CurrentDispatcher);
			Set(plugin, "_selectedHiddenBecauseHearthstoneInactive", true);
			Call(plugin, "ToggleOverlay");
			Require(!(bool)Get(plugin, "_selectedHiddenBecauseHearthstoneInactive")!, "ToggleOverlay did not clear inactive hide state");
		}

		private static void DisabledUnloadDoesNotOverwriteSettings()
		{
			WithIsolatedSettingsDirectory(_ =>
			{
				var saved = new PluginSettings { Left = 555, Top = 333, StrongestOverlayEnabled = true };
				saved.Save();
				saved.Left = 666;
				saved.Save();
				var path = PluginSettings.GetSettingsPath();
				Require(File.Exists(path + ".bak"), "Repeated save did not preserve backup file");

				var plugin = NewPlugin();
				plugin.GetType().GetMethod("OnUnload")!.Invoke(plugin, null);
				var reloaded = PluginSettings.Load();
				Require(reloaded.Left == 666 && reloaded.StrongestOverlayEnabled, "Unloading a disabled plugin overwrote saved settings");

				File.WriteAllText(path, "<broken>");
				var recovered = PluginSettings.Load();
				Require(recovered.Left == 555, "Backup recovery failed");
				recovered.Left = 777;
				recovered.SaveDeferred();
				recovered.FlushAndStopDeferredSaves();
				Require(PluginSettings.Load().Left == 777, "Recovered settings were not saved");
				File.WriteAllText(path, "<broken>");
				Require(PluginSettings.Load().Left == 555, "Invalid primary overwrote the usable backup");
			});
		}

		private static void LifecycleSmoke()
		{
			WithIsolatedSettingsDirectory(_ =>
			{
				// Real WPF dispatcher and HDT dependencies, without launching the game.
				var appType = Type.GetType("System.Windows.Application, PresentationFramework, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35", true)!;
				if(appType.GetProperty("Current")!.GetValue(null) == null)
					Activator.CreateInstance(appType);
				var plugin = NewPlugin();
				for(var cycle = 0; cycle < 2; cycle++)
				{
					plugin.GetType().GetMethod("OnLoad")!.Invoke(plugin, null);
					try
					{
						Require((bool)Get(plugin, "_loaded")!, "Plugin did not load");
						Call(plugin, "OnUpdateCore");
					}
					finally { plugin.GetType().GetMethod("OnUnload")!.Invoke(plugin, null); }
					Require(!(bool)Get(plugin, "_loaded")!, "Plugin did not unload");
					foreach(var timer in new[] { "_activationTimer", "_autoCloseTimer", "_strongestRefreshTimer", "_strongestInitialRefreshTimer" })
						Require(Get(plugin, timer) == null, "Timer survived unload: " + timer);
				}
			});
		}

		private static void CombatBoundary()
		{
			var plugin = NewPlugin();
			var settings = (PluginSettings)Get(plugin, "_settings")!;
			settings.StrongestOverlayEnabled = true;
			settings.StrongestUpdateDuringCombat = true;
			settings.StrongestMetric = PluginSettings.StrongestMetricAttack;
			Call(plugin, "UpdateStrongestPhaseState", false);
			Set(plugin, "_lastStrongestStats", Stats("SOLD_A", 1000));
			Call(plugin, "UpdateStrongestPhaseState", true);
			Require(Get(plugin, "_combatBestStats") == null, "Recruit snapshot seeded a new combat");
			Require(Get(plugin, "_lastStrongestStats") == null, "Stale Recruit result remains displayable while waiting for combat data");
			var b = Stats("B", 100);
			Require(ReferenceEquals(b, Call(plugin, "RememberCombatBest", b)), "First current-combat candidate did not win");
			var buffed = Stats("B", 200);
			Require(ReferenceEquals(buffed, Call(plugin, "RememberCombatBest", buffed)), "Combat buff was not remembered");
			Require(ReferenceEquals(buffed, Call(plugin, "RememberCombatBest", Stats("C", 50))), "Observed combat maximum was lost after death");
			Set(plugin, "_lastStrongestStats", buffed);
			Set(plugin, "_uiDispatcher", Dispatcher.CurrentDispatcher);
			Set(plugin, "_appliedStrongestOverlayEnabled", true);
			Set(plugin, "_appliedStrongestMetric", PluginSettings.StrongestMetricAttack);
			settings.StrongestMinimumEnabled = true;
			settings.StrongestMinimumValue = 500;
			Call(plugin, "ApplyStrongestRefreshSettings", false);
			Require(Get(plugin, "_lastStrongestStats") == null, "Raising threshold did not hide current MVP stats");
			Require(ReferenceEquals(buffed, Get(plugin, "_combatBestStats")), "Raising threshold discarded remembered combat maximum");
			settings.StrongestMinimumEnabled = false;
			settings.StrongestMinimumValue = 0;
			Call(plugin, "StopStrongestRefreshTimer");
			Call(plugin, "StopStrongestInitialRefreshTimer");
			Call(plugin, "UpdateStrongestPhaseState", true);
			Require(ReferenceEquals(buffed, Get(plugin, "_combatBestStats")), "Repeated combat observation reset the maximum");
			settings.StrongestMetric = PluginSettings.StrongestMetricHealth;
			Require(ReferenceEquals(b, Call(plugin, "RememberCombatBest", b)), "Metric change reused an incompatible maximum");
			Call(plugin, "UpdateStrongestPhaseState", false);
			Call(plugin, "UpdateStrongestPhaseState", true);
			Require(Get(plugin, "_combatBestStats") == null, "Previous combat survived next combat boundary");
			settings.StrongestOverlayEnabled = false;
			Call(plugin, "UpdateStrongestPhaseState", true);
			settings.StrongestOverlayEnabled = true;
			Call(plugin, "UpdateStrongestPhaseState", true);
			Require(Get(plugin, "_combatBestStats") == null, "Re-enabled MVP inherited stale combat data");
		}

		private static void ImageRequestCancellation()
		{
			using var viewModel = new BigStatsViewModel();
			var begin = typeof(BigStatsViewModel).GetMethod("BeginImageRequest", BindingFlags.Instance | BindingFlags.NonPublic)!;
			var result = begin.Invoke(viewModel, null)!;
			var token = (CancellationToken)result.GetType().GetField("Item2")!.GetValue(result)!;
			Require(!token.IsCancellationRequested, "Fresh image request should not be cancelled");
			viewModel.CancelPendingImageLoad();
			Require(token.IsCancellationRequested, "CancelPendingImageLoad must cancel the active image request token");
		}
	}
}
