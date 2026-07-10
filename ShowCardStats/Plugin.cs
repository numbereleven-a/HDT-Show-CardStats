using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Plugins;

namespace ShowCardStats
{
	public sealed class Plugin : IPlugin
	{
		private const int VkControl = 0x11;
		private const int VkShift = 0x10;
		private const int VkMenu = 0x12;
		private readonly BattlegroundsEntityResolver _battlegroundsResolver = new BattlegroundsEntityResolver();
		private readonly WarbandsStatsResolver _warbandsResolver = new WarbandsStatsResolver();
		private PluginSettings _settings = new PluginSettings();
		private BigStatsViewModel? _viewModel;
		private BigStatsOverlayWindow? _window;
		private SettingsWindow? _settingsWindow;
		private DispatcherTimer? _autoCloseTimer;
		private MenuItem? _menuItem;
		private bool _loaded;
		private bool _activationButtonWasDown;
		private bool _hiddenBecauseHearthstoneInactive;

		public string Name => "ShowCardStats";
		public string Description => "Shows a movable Battlegrounds minion stats overlay with a configurable mouse shortcut.";
		public string ButtonText => "Options";
		public string Author => "Local";
		public Version Version => new Version(1, 3);
		public MenuItem MenuItem => _menuItem ??= BuildMenu();

		public void OnLoad()
		{
			_settings = PluginSettings.Load();
			_viewModel = new BigStatsViewModel { FontSize = _settings.FontSize, Scale = _settings.Scale };
			_menuItem = BuildMenu();
			_loaded = true;
			Diagnostics.Info("Loaded.");
		}

		public void OnUnload()
		{
			_loaded = false;
			_activationButtonWasDown = false;
			_hiddenBecauseHearthstoneInactive = false;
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

			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				HideOverlay();
				return;
			}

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
					_activationButtonWasDown = false;
					return;
				}
				HideOverlayForInactiveHearthstone(restoreOnReturn: true);
				return;
			}
			RestoreOverlayAfterHearthstoneReturns();

			var state = GetAsyncKeyState(GetActivationVirtualKey());
			var wasPressedSinceLastCall = (state & 0x0001) != 0;
			var isDown = (state & 0x8000) != 0;
			if((isDown || wasPressedSinceLastCall) && !_activationButtonWasDown && IsActivationModifierDown())
				SafeTryShowStatsFromRightClick();
			_activationButtonWasDown = isDown;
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

		private void TryShowStatsFromRightClick()
		{
			if(_battlegroundsResolver.TryResolve(out var stats) && stats != null)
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
				Diagnostics.Warn("Activation shortcut handling failed: " + ex.Message);
			}
		}

		private void ShowStats(ResolvedStats stats)
		{
			Application.Current.Dispatcher.Invoke(() =>
			{
				EnsureWindow();
				ApplySettingsToOverlay();
				_viewModel!.Update(stats, _settings.UseThousandsSeparators, !_settings.HideCardImage);
				if(!_window!.IsVisible)
					_window.Show();
				RestartAutoCloseTimer();
			});
		}

		private void EnsureWindow()
		{
			if(_window != null)
				return;
			_window = new BigStatsOverlayWindow(_viewModel!, _settings, HideOverlayByUser, IsActivationMouseButton, IsActivationModifierDown);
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
				_settingsWindow = new SettingsWindow(_settings, ApplySettingsFromOptions, ResetPosition);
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
				_viewModel.ShowCardImage = !_settings.HideCardImage;
			}
			if(_window != null)
				_window.Opacity = _settings.Opacity;
			if(_viewModel != null)
				_viewModel.BackgroundOpacity = _settings.BackgroundOpacity;
		}

		private void ApplySettingsFromOptions()
		{
			ApplySettingsToOverlay();
			if(_window?.IsVisible == true)
				RestartAutoCloseTimer();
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
			_hiddenBecauseHearthstoneInactive = false;
			_activationButtonWasDown = false;
			InvokeOnUi(() =>
			{
				StopAutoCloseTimer();
				if(_window?.IsVisible != true)
					return;
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideOverlayByUser()
		{
			InvokeOnUi(() =>
			{
				_hiddenBecauseHearthstoneInactive = false;
				_activationButtonWasDown = true;
				StopAutoCloseTimer();
				if(_window == null)
					return;
				_window.Hide();
				_window.SavePosition();
			});
		}

		private void HideOverlayForInactiveHearthstone(bool restoreOnReturn)
		{
			_activationButtonWasDown = false;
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
			var game = Core.Game;
			if(game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				_hiddenBecauseHearthstoneInactive = false;
				return;
			}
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

		private int GetActivationVirtualKey()
		{
			return _settings.ActivationMouseButton switch
			{
				"Middle" => 0x04,
				"XButton1" => 0x05,
				"XButton2" => 0x06,
				_ => 0x02,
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
