using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Plugins;
using Hearthstone_Deck_Tracker.Utility;

namespace ShowCardStats
{
	public sealed class Plugin : IPlugin
	{
		private const int VkLButton = 0x01;
		private const int VkRButton = 0x02;
		private const int SmSwapButton = 23;
		private const int VkControl = 0x11;
		private const int VkShift = 0x10;
		private const int VkMenu = 0x12;
		private static readonly TimeSpan StrongestInitialRefreshDelay = TimeSpan.FromMilliseconds(750);
		private readonly BattlegroundsEntityResolver _battlegroundsResolver = new BattlegroundsEntityResolver();
		private readonly StrongestMinionResolver _strongestResolver = new StrongestMinionResolver();
		private PluginSettings _settings = new PluginSettings();
		private BigStatsViewModel? _viewModel;
		private BigStatsViewModel? _strongestViewModel;
		private BigStatsOverlayWindow? _window;
		private BigStatsOverlayWindow? _strongestWindow;
		private SettingsWindow? _settingsWindow;
		private DispatcherTimer? _activationTimer;
		private DispatcherTimer? _autoCloseTimer;
		private DispatcherTimer? _strongestRefreshTimer;
		private DispatcherTimer? _strongestInitialRefreshTimer;
		private Dispatcher? _uiDispatcher;
		private MenuItem? _menuItem;
		private bool _loaded;
		private bool _activationButtonWasDown;
		private bool _overlayShortcutInProgress;
		private DateTime _nextUpdateFailureLogUtc;
		private bool _selectedHiddenBecauseHearthstoneInactive;
		private bool _strongestHiddenBecauseHearthstoneInactive;
		private bool _strongestHasStats;
		private bool? _lastCombatPhase;
		private ResolvedStats? _lastStrongestStats;
		private ResolvedStats? _combatBestStats;
		private string _combatBestMetric = PluginSettings.StrongestMetricCombined;
		private string _appliedStrongestMetric = PluginSettings.StrongestMetricCombined;
		private bool _appliedStrongestUpdateDuringCombat;
		private double _appliedStrongestRefreshSeconds = 10;
		private bool _appliedStrongestMinimumEnabled;
		private long _appliedStrongestMinimumValue;
		private bool _appliedStrongestOverlayEnabled;

		public string Name => "ShowCardStats";
		public string Description => "Shows movable Battlegrounds minion stat overlays with a configurable mouse shortcut.\nGitHub: https://github.com/numbereleven-a/HDT-Show-CardStats";
		public string ButtonText => "Settings";
		public string Author => "numbereleven-a";
		public Version Version => PluginVersion.FromAssemblyVersion(typeof(Plugin).Assembly.GetName().Version);
		public MenuItem MenuItem => _menuItem ??= BuildMenu();

		public void OnLoad()
		{
			_uiDispatcher = Application.Current?.Dispatcher
			                ?? throw new InvalidOperationException("HDT UI dispatcher is unavailable.");
			_settings = PluginSettings.Load();
			_viewModel = new BigStatsViewModel { FontSize = _settings.FontSize, Scale = _settings.Scale };
			_strongestViewModel = new BigStatsViewModel { FontSize = _settings.FontSize, Scale = _settings.StrongestScale, OverlayLabel = "MVP" };
			Helper.CardLanguageChanged += OnCardAssetsChanged;
			ConfigWrapper.Bindable.CardResolutionChanged += OnCardAssetsChanged;
			_menuItem = BuildMenu();
			_loaded = true;
			InvokeOnUi(() =>
			{
				ApplySettingsToOverlays();
				ApplyStrongestRefreshSettings(forceRefresh: true);
			});
			Diagnostics.Info("Loaded.");
		}

		public void OnUnload()
		{
			if(!_loaded)
				return;
			_loaded = false;
			Helper.CardLanguageChanged -= OnCardAssetsChanged;
			ConfigWrapper.Bindable.CardResolutionChanged -= OnCardAssetsChanged;
			_activationButtonWasDown = false;
			_overlayShortcutInProgress = false;
			_selectedHiddenBecauseHearthstoneInactive = false;
			_strongestHiddenBecauseHearthstoneInactive = false;
			_strongestHasStats = false;
			_lastStrongestStats = null;
			_combatBestStats = null;
			_lastCombatPhase = null;
			var viewModel = _viewModel;
			var strongestViewModel = _strongestViewModel;
			_viewModel = null;
			_strongestViewModel = null;
			InvokeOnUi(() =>
			{
				StopActivationPolling();
				StopAutoCloseTimer();
				StopStrongestRefreshTimer();
				StopStrongestInitialRefreshTimer();
				var window = _window;
				_window = null;
				if(window != null)
				{
					window.SavePosition();
					window.ClosePermanently();
				}
				var strongestWindow = _strongestWindow;
				_strongestWindow = null;
				if(strongestWindow != null)
				{
					strongestWindow.SavePosition();
					strongestWindow.ClosePermanently();
				}
				if(_settingsWindow != null)
				{
					_settingsWindow.Close();
					_settingsWindow = null;
				}
				viewModel?.Dispose();
				strongestViewModel?.Dispose();
			});
			_settings.FlushAndStopDeferredSaves();
			_uiDispatcher = null;
			Diagnostics.Info("Unloaded.");
		}

		public void OnButtonPress()
		{
			ShowOptions();
		}

		public void OnUpdate()
		{
			try
			{
				OnUpdateCore();
			}
			catch(Exception ex)
			{
				var now = DateTime.UtcNow;
				if(now < _nextUpdateFailureLogUtc)
					return;
				_nextUpdateFailureLogUtc = now.AddSeconds(30);
				Diagnostics.Warn("Update failed: " + ex);
			}
		}

		private void OnUpdateCore()
		{
			if(!_loaded)
				return;

			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				SetActivationPolling(false);
				HideAllOverlays();
				return;
			}
			SetActivationPolling(_settings.SelectedCardOverlayEnabled);

			UpdateStrongestPhaseState(game.IsBattlegroundsCombatPhase);

			var hearthstoneWindow = User32.GetHearthstoneWindow();
			if(hearthstoneWindow == IntPtr.Zero)
			{
				HideOverlayForInactiveHearthstone(restoreOnReturn: false);
				return;
			}
			if(User32.GetHearthstoneWindowState() == WindowState.Minimized)
			{
				HideOverlayForInactiveHearthstone(restoreOnReturn: true);
				return;
			}

			if(!User32.IsHearthstoneInForeground())
			{
				if(_overlayShortcutInProgress || IsOverlayBeingInteractedWith())
					return;
				HideOverlayForInactiveHearthstone(restoreOnReturn: true);
				return;
			}
			RestoreOverlaysAfterHearthstoneReturns();
		}

		private void StartActivationPolling()
		{
			StopActivationPolling();
			_activationTimer = new DispatcherTimer(DispatcherPriority.Input)
			{
				Interval = TimeSpan.FromMilliseconds(16),
			};
			_activationTimer.Tick += ActivationTimerOnTick;
			_activationTimer.Start();
		}

		private void SetActivationPolling(bool enabled)
		{
			var shouldRun = enabled || _overlayShortcutInProgress;
			if(shouldRun == (_activationTimer != null))
				return;
			InvokeOnUi(() =>
			{
				// MVP shortcuts also need release detection when Selected is disabled.
				if(enabled || _overlayShortcutInProgress)
				{
					if(_activationTimer == null)
						StartActivationPolling();
				}
				else
					StopActivationPolling();
			});
		}

		private void StopActivationPolling()
		{
			if(_activationTimer == null)
				return;
			_activationTimer.Stop();
			_activationTimer.Tick -= ActivationTimerOnTick;
			_activationTimer = null;
		}

		private void ActivationTimerOnTick(object? sender, EventArgs e)
		{
			try
			{
				ActivationTimerOnTickCore();
			}
			catch(Exception ex)
			{
				_activationButtonWasDown = false;
				Diagnostics.Warn("Activation polling failed: " + ex);
			}
		}

		private void ActivationTimerOnTickCore()
		{
			if(!_loaded)
				return;
			var activationButtonDown = (GetAsyncKeyState(GetActivationVirtualKey()) & 0x8000) != 0;
			if(_overlayShortcutInProgress)
			{
				_activationButtonWasDown = activationButtonDown;
				if(!activationButtonDown)
					_overlayShortcutInProgress = false;
				return;
			}
			var game = Core.Game;
			var canActivate = _settings.SelectedCardOverlayEnabled
			                  && game != null
			                  && !game.IsInMenu
			                  && game.IsBattlegroundsMatch
			                  && User32.GetHearthstoneWindow() != IntPtr.Zero
			                  && User32.IsHearthstoneInForeground();
			var isDown = canActivate && activationButtonDown;
			if(isDown && !_activationButtonWasDown && IsActivationModifierDown() && !IsOverlayBeingInteractedWith())
				SafeTryShowStatsFromRightClick();
			_activationButtonWasDown = isDown;
		}

		private MenuItem BuildMenu()
		{
			var root = new MenuItem { Header = "Show Card Stats" };
			var toggle = new MenuItem { Header = "Show/Hide" };
			toggle.Click += (_, __) => ToggleOverlay();
			root.Items.Add(toggle);

			var options = new MenuItem { Header = "Options" };
			options.Click += (_, __) => ShowOptions();
			root.Items.Add(options);

			return root;
		}

		private void TryShowStatsFromRightClick()
		{
			if(!_settings.SelectedCardOverlayEnabled)
				return;
			if(_battlegroundsResolver.TryResolve(out var stats) && stats != null)
				ShowStats(stats);
		}

		private void SafeTryShowStatsFromRightClick()
		{
			try
			{
				TryShowStatsFromRightClick();
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Activation shortcut handling failed: " + ex);
			}
		}

		private void ShowStats(ResolvedStats stats)
		{
			if(!_settings.SelectedCardOverlayEnabled)
				return;
			InvokeOnUi(() =>
			{
				if(!_settings.SelectedCardOverlayEnabled)
					return;
				EnsureWindow();
				ApplySettingsToOverlays();
				_viewModel!.Update(stats, _settings.NumberSeparator, !_settings.HideCardImage);
				ShowOverlayWindow(_window!);
				RestartAutoCloseTimer();
			});
		}

		private void EnsureWindow()
		{
			if(_window != null)
				return;
			var window = new BigStatsOverlayWindow(
				_viewModel!,
				_settings,
				useStrongestPosition: false,
				HideOverlayByUser,
				HideOverlayByUser,
				IsActivationMouseButton,
				IsActivationModifierDown,
				StopAutoCloseTimer,
				OnSelectedWindowDragEnded);
			window.Closed += (_, __) =>
			{
				StopAutoCloseTimer();
				if(ReferenceEquals(_window, window))
					_window = null;
			};
			_window = window;
			ApplySettingsToOverlays();
		}

		private void EnsureStrongestWindow()
		{
			if(_strongestWindow != null)
				return;
			var window = new BigStatsOverlayWindow(
				_strongestViewModel!,
				_settings,
				useStrongestPosition: true,
				RefreshStrongestByUser,
				HideStrongestByUser,
				IsActivationMouseButton,
				IsActivationModifierDown);
			window.Closed += (_, __) =>
			{
				if(ReferenceEquals(_strongestWindow, window))
					_strongestWindow = null;
			};
			_strongestWindow = window;
			ApplySettingsToOverlays();
		}

		private void ToggleOverlay()
		{
			if(!_settings.SelectedCardOverlayEnabled)
			{
				HideSelectedCardOverlayForSetting();
				return;
			}
			InvokeOnUi(() =>
			{
				if(_window?.IsVisible == true || _selectedHiddenBecauseHearthstoneInactive)
				{
					_selectedHiddenBecauseHearthstoneInactive = false;
					StopAutoCloseTimer();
					_viewModel?.CancelPendingImageLoad();
					if(_window?.IsVisible == true)
					{
						_window.Hide();
						_window.SavePosition();
					}
					return;
				}
				var game = Core.Game;
				if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
					return;
				EnsureWindow();
				ApplySettingsToOverlays();
				var hearthstoneWindow = User32.GetHearthstoneWindow();
				if(OverlayVisibilityPolicy.CanShow(
					hearthstoneWindow != IntPtr.Zero,
					hearthstoneWindow != IntPtr.Zero && User32.GetHearthstoneWindowState() == WindowState.Minimized,
					User32.IsHearthstoneInForeground()))
				{
					ShowOverlayWindow(_window!);
					RestartAutoCloseTimer();
					_selectedHiddenBecauseHearthstoneInactive = false;
				}
				else if(hearthstoneWindow != IntPtr.Zero)
					_selectedHiddenBecauseHearthstoneInactive = true;
			});
		}

		private static void ShowOverlayWindow(BigStatsOverlayWindow window)
		{
			if(window.IsVisible)
				return;
			window.Show();
			window.ScheduleEnsureVisible();
		}

		private void ResetPosition()
		{
			InvokeOnUi(() =>
			{
				_settings.Left = 120;
				_settings.Top = 120;
				if(_window != null)
				{
					_window.Left = _settings.Left;
					_window.Top = _settings.Top;
				}
				_settings.SaveDeferred();
			});
		}

		private void ResetStrongestPosition()
		{
			InvokeOnUi(() =>
			{
				_settings.StrongestLeft = 360;
				_settings.StrongestTop = 120;
				if(_strongestWindow != null)
				{
					_strongestWindow.Left = _settings.StrongestLeft;
					_strongestWindow.Top = _settings.StrongestTop;
				}
				_settings.SaveDeferred();
			});
		}

		private void ShowOptions()
		{
			InvokeOnUi(() =>
			{
				if(_settingsWindow != null)
				{
					_settingsWindow.Activate();
					return;
				}
				_settingsWindow = new SettingsWindow(
					_settings,
					ApplySettingsFromOptions,
					ResetPosition,
					ResetStrongestPosition,
					ResetAllPositions);
				var mainWindow = Application.Current.MainWindow;
				if(mainWindow != null && mainWindow != _settingsWindow && mainWindow.IsLoaded && mainWindow.IsVisible)
					_settingsWindow.Owner = mainWindow;
				_settingsWindow.Closed += (_, __) => _settingsWindow = null;
				_settingsWindow.Show();
			});
		}

		private void ApplySettingsToOverlays()
		{
			_settings.Normalize();
			if(_viewModel != null)
			{
				_viewModel.FontSize = _settings.FontSize;
				_viewModel.Scale = _settings.Scale;
				_viewModel.ShowCardImage = !_settings.HideCardImage;
				_viewModel.BackgroundBehindDetailsOnly = _settings.BackgroundBehindDetailsOnly;
				_viewModel.NumberSeparator = _settings.NumberSeparator;
			}
			if(_strongestViewModel != null)
			{
				_strongestViewModel.OverlayLabel = _settings.StrongestShowLabel ? "MVP" : string.Empty;
				_strongestViewModel.FontSize = _settings.FontSize;
				_strongestViewModel.Scale = _settings.StrongestScale;
				_strongestViewModel.ShowCardImage = !_settings.StrongestHideCardImage;
				_strongestViewModel.BackgroundBehindDetailsOnly = _settings.StrongestBackgroundBehindDetailsOnly;
				_strongestViewModel.NumberSeparator = _settings.NumberSeparator;
			}
			if(_window != null)
			{
				_window.Opacity = _settings.Opacity;
				_window.PositionLocked = _settings.LockOverlayPositions;
			}
			if(_strongestWindow != null)
			{
				_strongestWindow.Opacity = _settings.StrongestOpacity;
				_strongestWindow.PositionLocked = _settings.LockOverlayPositions;
			}
			if(_viewModel != null)
				_viewModel.BackgroundOpacity = _settings.BackgroundOpacity;
			if(_strongestViewModel != null)
				_strongestViewModel.BackgroundOpacity = _settings.StrongestBackgroundOpacity;
			_window?.ScheduleEnsureVisible();
			_strongestWindow?.ScheduleEnsureVisible();
		}

		private void OnCardAssetsChanged()
		{
			var dispatcher = _uiDispatcher;
			if(dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
				return;
			dispatcher.BeginInvoke(new Action(() =>
			{
				if(!_loaded)
					return;
				BigStatsViewModel.InvalidatePreparedImageCache();
				_viewModel?.ReloadCardAssets();
				_strongestViewModel?.ReloadCardAssets();
			}), DispatcherPriority.Background);
		}

		private void ResetAllPositions()
		{
			InvokeOnUi(() =>
			{
				if(_window != null)
				{
					_window.Left = _settings.Left;
					_window.Top = _settings.Top;
				}
				if(_strongestWindow != null)
				{
					_strongestWindow.Left = _settings.StrongestLeft;
					_strongestWindow.Top = _settings.StrongestTop;
				}
			});
		}

		private void ApplySettingsFromOptions()
		{
			_overlayShortcutInProgress = false;
			_activationButtonWasDown = false;
			SetActivationPolling(false);
			ApplySettingsToOverlays();
			if(!_settings.SelectedCardOverlayEnabled)
				HideSelectedCardOverlayForSetting();
			ApplyStrongestRefreshSettings(forceRefresh: false);
			if(_window?.IsVisible == true)
				RestartAutoCloseTimer();
		}

		private void ApplyStrongestRefreshSettings(bool forceRefresh)
		{
			_settings.Normalize();
			var metricChanged = !string.Equals(_appliedStrongestMetric, _settings.StrongestMetric, StringComparison.Ordinal);
			var combatSettingChanged = _appliedStrongestUpdateDuringCombat != _settings.StrongestUpdateDuringCombat;
			var refreshIntervalChanged = Math.Abs(_appliedStrongestRefreshSeconds - _settings.StrongestRefreshSeconds) > 0.001;
			var thresholdChanged = _appliedStrongestMinimumEnabled != _settings.StrongestMinimumEnabled
			                       || _appliedStrongestMinimumValue != _settings.StrongestMinimumValue;
			var enabledChanged = _appliedStrongestOverlayEnabled != _settings.StrongestOverlayEnabled;
			if(metricChanged)
			{
				_combatBestStats = null;
				_combatBestMetric = _settings.StrongestMetric;
			}
			_appliedStrongestMetric = _settings.StrongestMetric;
			_appliedStrongestUpdateDuringCombat = _settings.StrongestUpdateDuringCombat;
			_appliedStrongestRefreshSeconds = _settings.StrongestRefreshSeconds;
			_appliedStrongestMinimumEnabled = _settings.StrongestMinimumEnabled;
			_appliedStrongestMinimumValue = _settings.StrongestMinimumValue;
			_appliedStrongestOverlayEnabled = _settings.StrongestOverlayEnabled;

			if(!_settings.StrongestOverlayEnabled)
			{
				StopStrongestRefreshTimer();
				StopStrongestInitialRefreshTimer();
				_lastCombatPhase = null;
				HideStrongestOverlay(clearStats: true);
				return;
			}
			if(thresholdChanged && _lastStrongestStats != null && !MeetsStrongestThreshold(_lastStrongestStats))
				HideStrongestOverlay(clearStats: true, clearCombatMemory: false);

			if(_strongestRefreshTimer == null || refreshIntervalChanged)
				StartStrongestRefreshTimer();
			var game = Core.Game;
			if(metricChanged && !forceRefresh && !_settings.StrongestUpdateDuringCombat && game?.IsBattlegroundsCombatPhase == true)
			{
				// Changing the metric is a one-off user request even when automatic combat updates are off.
				HideStrongestOverlay(clearStats: true);
				SafeTryRefreshStrongest(manual: true);
				return;
			}
			var canRefreshAfterCombatSettingChange = combatSettingChanged
			                                         && _settings.StrongestUpdateDuringCombat
			                                         && game?.IsBattlegroundsCombatPhase == true;
			if(StrongestRefreshPolicy.ShouldScheduleInitialRefresh(
				forceRefresh,
				metricChanged,
				thresholdChanged,
				canRefreshAfterCombatSettingChange,
				enabledChanged,
				_settings.StrongestOverlayEnabled))
				ScheduleStrongestInitialRefresh();
		}

		private void UpdateStrongestPhaseState(bool isCombatPhase)
		{
			if(!_settings.StrongestOverlayEnabled)
			{
				_lastCombatPhase = null;
				return;
			}
			if(_lastCombatPhase == isCombatPhase)
				return;
			_lastCombatPhase = isCombatPhase;
			if(isCombatPhase)
			{
				_combatBestMetric = _settings.StrongestMetric;
				// Recruit may contain a minion sold after the last refresh. Only
				// observations made in this combat can seed its remembered maximum.
				_combatBestStats = null;
				if(_settings.StrongestUpdateDuringCombat)
					HideStrongestOverlay(clearStats: true);
			}
			else
				_combatBestStats = null;
			if(!isCombatPhase || _settings.StrongestUpdateDuringCombat)
				ScheduleStrongestInitialRefresh();
		}

		private void StartStrongestRefreshTimer()
		{
			StopStrongestRefreshTimer();
			if(!_loaded || !_settings.StrongestOverlayEnabled)
				return;
			_strongestRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_settings.StrongestRefreshSeconds) };
			_strongestRefreshTimer.Tick += StrongestRefreshTimerOnTick;
			_strongestRefreshTimer.Start();
		}

		private void RestartStrongestRefreshTimer()
		{
			if(!_settings.StrongestOverlayEnabled)
				return;
			StartStrongestRefreshTimer();
		}

		private void StopStrongestRefreshTimer()
		{
			if(_strongestRefreshTimer == null)
				return;
			_strongestRefreshTimer.Stop();
			_strongestRefreshTimer.Tick -= StrongestRefreshTimerOnTick;
			_strongestRefreshTimer = null;
		}

		private void StrongestRefreshTimerOnTick(object? sender, EventArgs e)
		{
			SafeTryRefreshStrongest(manual: false);
		}

		private void ScheduleStrongestInitialRefresh(bool isRetry = false)
		{
			InvokeOnUi(() =>
			{
				StopStrongestInitialRefreshTimer();
				if(!_loaded || !_settings.StrongestOverlayEnabled)
					return;
				_strongestInitialRefreshTimer = new DispatcherTimer
				{
					Interval = isRetry ? TimeSpan.FromSeconds(1) : StrongestInitialRefreshDelay,
				};
				_strongestInitialRefreshTimer.Tick += (_, __) =>
				{
					StopStrongestInitialRefreshTimer();
					var refreshed = SafeTryRefreshStrongest(manual: false);
					if(!refreshed && !isRetry && CanAutomaticallyRefreshStrongest())
						ScheduleStrongestInitialRefresh(isRetry: true);
					else
						RestartStrongestRefreshTimer();
				};
				_strongestInitialRefreshTimer.Start();
			});
		}

		private void StopStrongestInitialRefreshTimer()
		{
			if(_strongestInitialRefreshTimer == null)
				return;
			_strongestInitialRefreshTimer.Stop();
			_strongestInitialRefreshTimer = null;
		}

		private bool CanAutomaticallyRefreshStrongest()
		{
			var game = Core.Game;
			return _loaded
			       && game != null
			       && StrongestRefreshPolicy.CanRefreshAutomatically(
				       _settings.StrongestOverlayEnabled,
				       game.IsBattlegroundsMatch,
				       game.IsInMenu,
				       game.IsBattlegroundsCombatPhase,
				       _settings.StrongestUpdateDuringCombat);
		}

		private bool SafeTryRefreshStrongest(bool manual)
		{
			try
			{
				return TryRefreshStrongest(manual);
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Strongest minion refresh failed: " + ex);
				return false;
			}
		}

		private bool TryRefreshStrongest(bool manual)
		{
			if(!_loaded || !_settings.StrongestOverlayEnabled)
				return false;
			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
				return false;
			// A refresh timer can run before the next HDT OnUpdate callback.
			UpdateStrongestPhaseState(game.IsBattlegroundsCombatPhase);
			if(!manual && !StrongestRefreshPolicy.CanRefreshAutomatically(
				   _settings.StrongestOverlayEnabled,
				   game.IsBattlegroundsMatch,
				   game.IsInMenu,
				   game.IsBattlegroundsCombatPhase,
				   _settings.StrongestUpdateDuringCombat))
				return false;
			var boardRead = _strongestResolver.TryReadBoardMvp(_settings.StrongestMetric, out var stats);
			if(stats == null)
			{
				if(game.IsBattlegroundsCombatPhase
				   && _combatBestStats != null
				   && MeetsStrongestThreshold(_combatBestStats))
				{
					ShowStrongestStats(_combatBestStats);
					return true;
				}
				if(!boardRead && manual && !game.IsBattlegroundsCombatPhase && _lastStrongestStats != null)
					return false;
				HideStrongestOverlay(clearStats: true, clearCombatMemory: !game.IsBattlegroundsCombatPhase);
				return false;
			}
			if(game.IsBattlegroundsCombatPhase)
				stats = RememberCombatBest(stats);
			if(!MeetsStrongestThreshold(stats))
			{
				HideStrongestOverlay(clearStats: true, clearCombatMemory: false);
				return false;
			}

			ShowStrongestStats(stats);
			return true;
		}

		private bool MeetsStrongestThreshold(ResolvedStats stats)
		{
			return !_settings.StrongestMinimumEnabled
			       || StrongestThresholdPolicy.IsExceeded(
				       stats.Attack,
				       stats.Health,
				       _settings.StrongestMetric,
				       _settings.StrongestMinimumValue);
		}

		private ResolvedStats RememberCombatBest(ResolvedStats current)
		{
			if(!string.Equals(_combatBestMetric, _settings.StrongestMetric, StringComparison.Ordinal))
			{
				_combatBestMetric = _settings.StrongestMetric;
				_combatBestStats = null;
			}
			if(_combatBestStats == null)
			{
				_combatBestStats = current;
				return current;
			}

			if(MvpCombatMemory.ShouldReplace(
				   new MinionStatsCandidate(_combatBestStats.Attack, _combatBestStats.Health),
				   new MinionStatsCandidate(current.Attack, current.Health),
				   _settings.StrongestMetric))
				_combatBestStats = current;
			return _combatBestStats;
		}

		private void ShowStrongestStats(ResolvedStats stats)
		{
			InvokeOnUi(() =>
			{
				var previous = _lastStrongestStats;
				var animateChange = _settings.StrongestChangeAnimationEnabled
				                    && previous != null
				                    && StrongestChangeDetector.HasChanged(
					                    previous.CardId,
					                    previous.Attack,
					                    previous.Health,
					                    stats.CardId,
					                    stats.Attack,
					                    stats.Health);
				EnsureStrongestWindow();
				ApplySettingsToOverlays();
				_strongestViewModel!.Update(stats, _settings.NumberSeparator, !_settings.StrongestHideCardImage);
				_strongestHasStats = true;
				_lastStrongestStats = stats;
				var hearthstoneWindow = User32.GetHearthstoneWindow();
				if(OverlayVisibilityPolicy.CanShow(
					hearthstoneWindow != IntPtr.Zero,
					hearthstoneWindow != IntPtr.Zero && User32.GetHearthstoneWindowState() == WindowState.Minimized,
					User32.IsHearthstoneInForeground()))
				{
					ShowOverlayWindow(_strongestWindow!);
					if(animateChange)
						_strongestWindow!.PlayMvpChangedAnimation();
					_strongestHiddenBecauseHearthstoneInactive = false;
				}
				else
					_strongestHiddenBecauseHearthstoneInactive = true;
			});
		}

		private void RefreshStrongestByUser()
		{
			BeginOverlayShortcutInteraction();
			_strongestWindow?.PlayRefreshAnimation();
			SafeTryRefreshStrongest(manual: true);
			RestartStrongestRefreshTimer();
		}

		private void HideStrongestByUser()
		{
			InvokeOnUi(() =>
			{
				_strongestHiddenBecauseHearthstoneInactive = false;
				if(_strongestWindow?.IsVisible != true)
					return;
				_strongestWindow.Hide();
				_strongestWindow.SavePosition();
			});
		}

		private void HideStrongestOverlay(bool clearStats, bool clearCombatMemory = true)
		{
			if(clearStats)
			{
				_strongestHasStats = false;
				_lastStrongestStats = null;
				if(clearCombatMemory)
					_combatBestStats = null;
			}
			_strongestHiddenBecauseHearthstoneInactive = false;
			InvokeOnUi(() =>
			{
				if(clearStats)
					_strongestViewModel?.Clear();
				if(_strongestWindow?.IsVisible != true)
					return;
				_strongestWindow.Hide();
				_strongestWindow.SavePosition();
			});
		}

		private void RestartAutoCloseTimer()
		{
			StopAutoCloseTimer();
			if(_settings.AutoCloseSeconds <= 0 || _window == null)
				return;

			_autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_settings.AutoCloseSeconds) };
			_autoCloseTimer.Tick += (_, __) =>
			{
				StopAutoCloseTimer();
				_viewModel?.CancelPendingImageLoad();
				var window = _window;
				if(window == null || !window.IsLoaded || !window.IsVisible)
					return;
				window.Hide();
				window.SavePosition();
			};
			_autoCloseTimer.Start();
		}

		private void OnSelectedWindowDragEnded()
		{
			if(_window?.IsVisible == true)
				RestartAutoCloseTimer();
		}

		private void StopAutoCloseTimer()
		{
			if(_autoCloseTimer == null)
				return;
			_autoCloseTimer.Stop();
			_autoCloseTimer = null;
		}

		private void HideSelectedCardOverlayForSetting()
		{
			_selectedHiddenBecauseHearthstoneInactive = false;
			InvokeOnUi(() =>
			{
				StopAutoCloseTimer();
				_viewModel?.CancelPendingImageLoad();
				if(_window?.IsVisible != true)
					return;
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideAllOverlays()
		{
			if(!_loaded)
				return;
			_selectedHiddenBecauseHearthstoneInactive = false;
			_strongestHiddenBecauseHearthstoneInactive = false;
			_strongestHasStats = false;
			_lastStrongestStats = null;
			_combatBestStats = null;
			_lastCombatPhase = null;
			_activationButtonWasDown = false;
			_overlayShortcutInProgress = false;
			InvokeOnUi(() =>
			{
				StopAutoCloseTimer();
				StopStrongestInitialRefreshTimer();
				_viewModel?.Clear();
				_strongestViewModel?.Clear();
				if(_window?.IsVisible == true)
				{
					_window.Hide();
					_window.SavePosition();
				}
				if(_strongestWindow?.IsVisible == true)
				{
					_strongestWindow.Hide();
					_strongestWindow.SavePosition();
				}
			});
		}

		private void HideOverlayByUser()
		{
			BeginOverlayShortcutInteraction();
			InvokeOnUi(() =>
			{
				_selectedHiddenBecauseHearthstoneInactive = false;
				StopAutoCloseTimer();
				_viewModel?.CancelPendingImageLoad();
				if(_window == null)
					return;
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideOverlayForInactiveHearthstone(bool restoreOnReturn)
		{
			_activationButtonWasDown = false;
			_overlayShortcutInProgress = false;
			InvokeOnUi(() =>
			{
				if(_window?.IsVisible == true)
				{
					StopAutoCloseTimer();
					_window.Hide();
					_selectedHiddenBecauseHearthstoneInactive = restoreOnReturn;
				}
				if(_strongestWindow?.IsVisible == true)
				{
					_strongestWindow.Hide();
					_strongestHiddenBecauseHearthstoneInactive = restoreOnReturn;
				}
			});
			if(!restoreOnReturn)
			{
				_selectedHiddenBecauseHearthstoneInactive = false;
				_strongestHiddenBecauseHearthstoneInactive = false;
			}
		}

		private void RestoreOverlaysAfterHearthstoneReturns()
		{
			if(!_selectedHiddenBecauseHearthstoneInactive && !_strongestHiddenBecauseHearthstoneInactive)
				return;
			var hearthstoneWindow = User32.GetHearthstoneWindow();
			if(!OverlayVisibilityPolicy.CanShow(
				hearthstoneWindow != IntPtr.Zero,
				hearthstoneWindow != IntPtr.Zero && User32.GetHearthstoneWindowState() == WindowState.Minimized,
				User32.IsHearthstoneInForeground()))
				return;
			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				_selectedHiddenBecauseHearthstoneInactive = false;
				_strongestHiddenBecauseHearthstoneInactive = false;
				return;
			}
			InvokeOnUi(() =>
			{
				ApplySettingsToOverlays();
				if(_selectedHiddenBecauseHearthstoneInactive
				   && _settings.SelectedCardOverlayEnabled
				   && _window != null)
				{
					ShowOverlayWindow(_window);
					RestartAutoCloseTimer();
				}
				if(_strongestHiddenBecauseHearthstoneInactive
				   && _settings.StrongestOverlayEnabled
				   && _strongestHasStats
				   && _strongestWindow != null)
					ShowOverlayWindow(_strongestWindow);
			});
			_selectedHiddenBecauseHearthstoneInactive = false;
			_strongestHiddenBecauseHearthstoneInactive = false;
		}

		private bool IsOverlayBeingInteractedWith()
		{
			return IsWindowBeingInteractedWith(_window) || IsWindowBeingInteractedWith(_strongestWindow);
		}

		private void BeginOverlayShortcutInteraction()
		{
			_overlayShortcutInProgress = true;
			_activationButtonWasDown = true;
			SetActivationPolling(_settings.SelectedCardOverlayEnabled);
		}

		private static bool IsWindowBeingInteractedWith(Window? window)
		{
			if(window == null)
				return false;
			try
			{
				return window.IsVisible && (window.IsMouseOver || window.IsKeyboardFocusWithin);
			}
			catch(InvalidOperationException)
			{
				return false;
			}
		}

		private void InvokeOnUi(Action action)
		{
			var dispatcher = _uiDispatcher;
			if(dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
				return;
			if(dispatcher.CheckAccess())
				action();
			else
				dispatcher.Invoke(action);
		}

		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int virtualKey);

		[DllImport("user32.dll")]
		private static extern int GetSystemMetrics(int nIndex);

		private int GetActivationVirtualKey()
		{
			return _settings.ActivationMouseButton switch
			{
				"Middle" => 0x04,
				"XButton1" => 0x05,
				"XButton2" => 0x06,
				_ => GetSystemMetrics(SmSwapButton) != 0 ? VkLButton : VkRButton,
			};
		}

		private bool IsActivationMouseButton(MouseButton button)
		{
			return _settings.ActivationMouseButton switch
			{
				"Middle" => button == MouseButton.Middle,
				"XButton1" => button == MouseButton.XButton1,
				"XButton2" => button == MouseButton.XButton2,
				_ => button == MouseButton.Right,
			};
		}

		private bool IsActivationModifierDown()
		{
			return _settings.ActivationModifierKey switch
			{
				"Ctrl" => IsKeyDown(VkControl),
				"Shift" => IsKeyDown(VkShift),
				"Alt" => IsKeyDown(VkMenu),
				_ => true,
			};
		}

		private static bool IsKeyDown(int virtualKey)
		{
			return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
		}
	}
}
