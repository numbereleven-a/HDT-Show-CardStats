using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Plugins;

namespace ShowCardStats
{
	public sealed class Plugin : IPlugin
	{
		private const int VkRButton = 0x02;
		private readonly BattlegroundsEntityResolver _battlegroundsResolver = new BattlegroundsEntityResolver();
		private readonly WarbandsStatsResolver _warbandsResolver = new WarbandsStatsResolver();
		private PluginSettings _settings = new PluginSettings();
		private BigStatsViewModel? _viewModel;
		private BigStatsOverlayWindow? _window;
		private SettingsWindow? _settingsWindow;
		private DispatcherTimer? _autoCloseTimer;
		private MenuItem? _menuItem;
		private HoverState? _hoverState;
		private bool _loaded;
		private bool _eventsHooked;
		private bool _rightButtonWasDown;
		private bool _hiddenBecauseHearthstoneInactive;

		public string Name => "ShowCardStats";
		public string Description => "Shows a movable Battlegrounds minion stats overlay on right click.";
		public string ButtonText => "Options";
		public string Author => "Local";
		public Version Version => new Version(1, 0);
		public MenuItem MenuItem => _menuItem ??= BuildMenu();

		public void OnLoad()
		{
			_settings = PluginSettings.Load();
			_viewModel = new BigStatsViewModel { FontSize = _settings.FontSize, Scale = _settings.Scale };
			_menuItem = BuildMenu();
			_loaded = true;
			HookGameEvents();
			Diagnostics.Info("Loaded.");
		}

		private void HookGameEvents()
		{
			if(_eventsHooked)
				return;
			GameEvents.OnPlayerMinionMouseOver.Add(OnPlayerMinionMouseOver);
			GameEvents.OnOpponentMinionMouseOver.Add(OnOpponentMinionMouseOver);
			GameEvents.OnMouseOverOff.Add(OnMouseOverOff);
			GameEvents.OnGameEnd.Add(HideOverlay);
			GameEvents.OnInMenu.Add(HideOverlay);
			_eventsHooked = true;
		}

		public void OnUnload()
		{
			_loaded = false;
			_hoverState = null;
			_rightButtonWasDown = false;
			_hiddenBecauseHearthstoneInactive = false;
			UnhookGameEvents();
			InvokeOnUi(() =>
			{
				if(_window != null)
				{
					_window.SavePosition();
					_window.Close();
					_window = null;
				}
				if(_settingsWindow != null)
				{
					_settingsWindow.Close();
					_settingsWindow = null;
				}
				StopAutoCloseTimer();
			});
			_settings.Save();
			Diagnostics.Info("Unloaded.");
		}

		public void OnButtonPress()
		{
			ShowOptions();
		}

		public void OnUpdate()
		{
			if(!_loaded)
				return;

			var hearthstoneWindow = User32.GetHearthstoneWindow();
			if(hearthstoneWindow == IntPtr.Zero)
			{
				HideOverlayForInactiveHearthstone(restoreOnReturn: false);
				return;
			}

			if(!User32.IsHearthstoneInForeground())
			{
				if(IsOverlayBeingInteractedWith())
				{
					_rightButtonWasDown = false;
					return;
				}
				HideOverlayForInactiveHearthstone(restoreOnReturn: true);
				return;
			}
			RestoreOverlayAfterHearthstoneReturns();

			var state = GetAsyncKeyState(VkRButton);
			var wasPressedSinceLastCall = (state & 0x0001) != 0;
			var isDown = (state & 0x8000) != 0;
			if((isDown || wasPressedSinceLastCall) && !_rightButtonWasDown)
				SafeTryShowStatsFromRightClick();
			_rightButtonWasDown = isDown;
		}

		private MenuItem BuildMenu()
		{
			var root = new MenuItem { Header = "Show Card Stats" };
			var toggle = new MenuItem { Header = "Show/Hide" };
			toggle.Click += (_, __) => ToggleOverlay();
			root.Items.Add(toggle);

			var reset = new MenuItem { Header = "Reset position" };
			reset.Click += (_, __) => ResetPosition();
			root.Items.Add(reset);

			var options = new MenuItem { Header = "Options" };
			options.Click += (_, __) => ShowOptions();
			root.Items.Add(options);

			var separators = new MenuItem { Header = "Thousands separators", IsCheckable = true, IsChecked = _settings.UseThousandsSeparators };
			separators.Click += (_, __) =>
			{
				_settings.UseThousandsSeparators = separators.IsChecked;
				_settings.Save();
			};
			root.Items.Add(separators);
			return root;
		}

		private void OnPlayerMinionMouseOver(Card card)
		{
			if(!_loaded)
				return;
			_hoverState = new HoverState(card.Id, BoardSide.Player, DateTime.UtcNow);
		}

		private void OnOpponentMinionMouseOver(Card card)
		{
			if(!_loaded)
				return;
			_hoverState = new HoverState(card.Id, BoardSide.Opponent, DateTime.UtcNow);
		}

		private void OnMouseOverOff()
		{
			if(!_loaded)
				return;
			// Keep the last minion target briefly; HDT may fire mouse-off during tiny cursor movements before the right-click is processed.
		}

		private void TryShowStatsFromRightClick()
		{
			if(_battlegroundsResolver.TryResolve(_hoverState, out var stats) && stats != null)
			{
				ShowStats(stats);
				return;
			}

			if(_warbandsResolver.TryResolve(out stats) && stats != null)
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
				Diagnostics.Warn("Right-click handling failed: " + ex.Message);
			}
		}

		private void UnhookGameEvents()
		{
			if(!_eventsHooked)
				return;
			RemoveAction(GameEvents.OnPlayerMinionMouseOver, (Action<Card>)OnPlayerMinionMouseOver, nameof(GameEvents.OnPlayerMinionMouseOver));
			RemoveAction(GameEvents.OnOpponentMinionMouseOver, (Action<Card>)OnOpponentMinionMouseOver, nameof(GameEvents.OnOpponentMinionMouseOver));
			RemoveAction(GameEvents.OnMouseOverOff, (Action)OnMouseOverOff, nameof(GameEvents.OnMouseOverOff));
			RemoveAction(GameEvents.OnGameEnd, (Action)HideOverlay, nameof(GameEvents.OnGameEnd));
			RemoveAction(GameEvents.OnInMenu, (Action)HideOverlay, nameof(GameEvents.OnInMenu));
			_eventsHooked = false;
		}

		private static void RemoveAction<T>(object actionList, Action<T> action, string eventName)
		{
			var field = actionList.GetType().GetField("_actions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			if(field?.GetValue(actionList) is not IList actions)
			{
				Diagnostics.Warn("Could not unhook " + eventName + ": HDT ActionList internals were not found.");
				return;
			}
			var removed = 0;
			for(var i = actions.Count - 1; i >= 0; i--)
			{
				if(actions[i] is Tuple<object, Action<T>> tuple && tuple.Item2 == action)
				{
					actions.RemoveAt(i);
					removed++;
				}
			}
			if(removed == 0)
				Diagnostics.Warn("Could not unhook " + eventName + ": handler was not found.");
		}

		private static void RemoveAction(object actionList, Action action, string eventName)
		{
			var field = actionList.GetType().GetField("_actions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			if(field?.GetValue(actionList) is not IList actions)
			{
				Diagnostics.Warn("Could not unhook " + eventName + ": HDT ActionList internals were not found.");
				return;
			}
			var removed = 0;
			for(var i = actions.Count - 1; i >= 0; i--)
			{
				if(actions[i] is Tuple<object, Action> tuple && tuple.Item2 == action)
				{
					actions.RemoveAt(i);
					removed++;
				}
			}
			if(removed == 0)
				Diagnostics.Warn("Could not unhook " + eventName + ": handler was not found.");
		}

		private void ShowStats(ResolvedStats stats)
		{
			Application.Current.Dispatcher.Invoke(() =>
			{
				EnsureWindow();
				ApplySettingsToOverlay();
				_viewModel!.Update(stats, _settings.UseThousandsSeparators);
				if(!_window!.IsVisible)
					_window.Show();
				RestartAutoCloseTimer();
			});
		}

		private void EnsureWindow()
		{
			if(_window != null)
				return;
			_window = new BigStatsOverlayWindow(_viewModel!, _settings, HideOverlayByUser);
			ApplySettingsToOverlay();
		}

		private void ToggleOverlay()
		{
			Application.Current.Dispatcher.Invoke(() =>
			{
				EnsureWindow();
				if(_window!.IsVisible)
				{
					_window.Hide();
					_window.SavePosition();
				}
				else
				{
					ApplySettingsToOverlay();
					_window.Show();
					RestartAutoCloseTimer();
				}
			});
		}

		private void ResetPosition()
		{
			Application.Current.Dispatcher.Invoke(() =>
			{
				_settings.Left = 120;
				_settings.Top = 120;
				if(_window != null)
				{
					_window.Left = _settings.Left;
					_window.Top = _settings.Top;
					_window.SavePosition();
				}
				else
					_settings.Save();
			});
		}

		private void ShowOptions()
		{
			Application.Current.Dispatcher.Invoke(() =>
			{
				if(_settingsWindow != null)
				{
					_settingsWindow.Activate();
					return;
				}
				_settingsWindow = new SettingsWindow(_settings, ApplySettingsToOverlay);
				var mainWindow = Application.Current.MainWindow;
				if(mainWindow != null && mainWindow != _settingsWindow && mainWindow.IsLoaded && mainWindow.IsVisible)
					_settingsWindow.Owner = mainWindow;
				_settingsWindow.Closed += (_, __) => _settingsWindow = null;
				_settingsWindow.Show();
			});
		}

		private void ApplySettingsToOverlay()
		{
			_settings.Normalize();
			if(_viewModel != null)
			{
				_viewModel.FontSize = _settings.FontSize;
				_viewModel.Scale = _settings.Scale;
			}
			if(_window != null)
				_window.Opacity = _settings.Opacity;
			if(_viewModel != null)
				_viewModel.BackgroundOpacity = _settings.BackgroundOpacity;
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
				if(_window == null)
					return;
				_window.Hide();
				_window.SavePosition();
			};
			_autoCloseTimer.Start();
		}

		private void StopAutoCloseTimer()
		{
			if(_autoCloseTimer == null)
				return;
			_autoCloseTimer.Stop();
			_autoCloseTimer = null;
		}

		private void HideOverlay()
		{
			if(!_loaded)
				return;
			Application.Current.Dispatcher.Invoke(() =>
			{
				if(_window == null)
					return;
				StopAutoCloseTimer();
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideOverlayByUser()
		{
			InvokeOnUi(() =>
			{
				_hiddenBecauseHearthstoneInactive = false;
				_rightButtonWasDown = true;
				StopAutoCloseTimer();
				if(_window == null)
					return;
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideOverlayForInactiveHearthstone(bool restoreOnReturn)
		{
			_rightButtonWasDown = false;
			InvokeOnUi(() =>
			{
				if(_window?.IsVisible != true)
					return;
				StopAutoCloseTimer();
				_window.Hide();
				_hiddenBecauseHearthstoneInactive = restoreOnReturn;
			});
			if(!restoreOnReturn)
				_hiddenBecauseHearthstoneInactive = false;
		}

		private void RestoreOverlayAfterHearthstoneReturns()
		{
			if(!_hiddenBecauseHearthstoneInactive)
				return;
			InvokeOnUi(() =>
			{
				if(_window == null)
					return;
				ApplySettingsToOverlay();
				_window.Show();
				RestartAutoCloseTimer();
			});
			_hiddenBecauseHearthstoneInactive = false;
		}

		private bool IsOverlayBeingInteractedWith()
		{
			var window = _window;
			if(window == null || !window.IsVisible)
				return false;
			try
			{
				return window.IsMouseOver || window.IsKeyboardFocusWithin;
			}
			catch(InvalidOperationException)
			{
				return false;
			}
		}

		private static void InvokeOnUi(Action action)
		{
			var dispatcher = Application.Current?.Dispatcher;
			if(dispatcher == null || dispatcher.CheckAccess())
				action();
			else
				dispatcher.Invoke(action);
		}

		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int virtualKey);
	}
}
