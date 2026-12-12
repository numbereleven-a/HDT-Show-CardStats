using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace ShowCardStats
{
	public partial class SettingsWindow : Window
	{
		private sealed class NumberSeparatorChoice
		{
			public NumberSeparatorChoice(string value, string label)
			{
				Value = value;
				Label = label;
			}

			public string Value { get; }
			private string Label { get; }
			public override string ToString() => Label;
		}

		private sealed class StrongestMetricChoice
		{
			public StrongestMetricChoice(string value, string label)
			{
				Value = value;
				Label = label;
			}

			public string Value { get; }
			private string Label { get; }
			public override string ToString() => Label;
		}

		private readonly PluginSettings _settings;
		private readonly Action _apply;
		private readonly Action _resetPosition;
		private readonly Action _resetStrongestPosition;
		private readonly Action _resetAllPositions;
		private readonly NumberSeparatorChoice[] _separatorChoices;
		private readonly StrongestMetricChoice[] _strongestMetricChoices;
		private readonly Version _installedVersion;
		private readonly VersionChecker _versionChecker = new VersionChecker();
		private CancellationTokenSource? _updateCheckCancellation;
		private bool _closed;
		private bool _loading = true;
		private bool _dirty;
		private const double DefaultWindowWidth = 460;
		private const double DefaultWindowHeight = 760;

		public SettingsWindow(
			PluginSettings settings,
			Action apply,
			Action resetPosition,
			Action resetStrongestPosition,
			Action resetAllPositions)
		{
			_settings = settings;
			_apply = apply;
			_resetPosition = resetPosition;
			_resetStrongestPosition = resetStrongestPosition;
			_resetAllPositions = resetAllPositions;
			InitializeComponent();
			CoffeeIcon.Source = new CroppedBitmap(LoadImage("Coffee.png"), new Int32Rect(20, 13, 28, 26));
			ActivationMouseButtonComboBox.ItemsSource = new[] { "Right", "Middle", "XButton1", "XButton2" };
			ActivationModifierKeyComboBox.ItemsSource = new[] { "None", "Ctrl", "Shift", "Alt" };
			_separatorChoices = new[]
			{
				new NumberSeparatorChoice(PluginSettings.SeparatorNone, "None (2147483647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorDot, "Dot (2.147.483.647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorComma, "Comma (2,147,483,647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorSpace, "Space (2 147 483 647)"),
			};
			NumberSeparatorComboBox.ItemsSource = _separatorChoices;
			_strongestMetricChoices = new[]
			{
				new StrongestMetricChoice(PluginSettings.StrongestMetricAttack, "Highest attack"),
				new StrongestMetricChoice(PluginSettings.StrongestMetricHealth, "Highest health"),
				new StrongestMetricChoice(PluginSettings.StrongestMetricCombined, "Highest combined stats"),
			};
			StrongestMetricComboBox.ItemsSource = _strongestMetricChoices;
			_installedVersion = PluginVersion.FromAssemblyVersion(typeof(Plugin).Assembly.GetName().Version);
			SetVersionStatus();
			CompatibilityWarning.Visibility = HdtBoardHitTestApi.IsBindingUnsupported ? Visibility.Visible : Visibility.Collapsed;
			LoadSettingsIntoControls();
		}

		private async void CheckForUpdatesButton_OnClick(object sender, RoutedEventArgs e)
		{
			if(_updateCheckCancellation != null)
				return;
			var cancellation = new CancellationTokenSource();
			_updateCheckCancellation = cancellation;
			CheckForUpdatesButton.IsEnabled = false;
			SetVersionStatus("checking...");
			try
			{
				var result = await _versionChecker.CheckAsync(_installedVersion, cancellation.Token);
				if(_closed || cancellation.IsCancellationRequested)
					return;
				if(result.UpdateAvailable)
					SetUpdateAvailableStatus(result.DisplayVersion);
				else
					SetVersionStatus("latest");
			}
			catch(OperationCanceledException) when(cancellation.IsCancellationRequested)
			{
			}
			catch(Exception ex)
			{
				if(!_closed)
					SetVersionStatus("check failed");
				Diagnostics.Warn("Update check failed: " + ex.GetType().Name + ": " + ex.Message);
			}
			finally
			{
				if(ReferenceEquals(_updateCheckCancellation, cancellation))
				{
					_updateCheckCancellation = null;
					if(!_closed)
						CheckForUpdatesButton.IsEnabled = true;
				}
				cancellation.Dispose();
			}
		}

		private void SetVersionStatus(string? status = null)
		{
			VersionValue.Inlines.Clear();
			VersionValue.Text = "Version " + _installedVersion
			                    + (string.IsNullOrEmpty(status) ? string.Empty : " \u2014 " + status);
		}

		private void SetUpdateAvailableStatus(string availableVersion)
		{
			VersionValue.Text = string.Empty;
			VersionValue.Inlines.Clear();
			VersionValue.Inlines.Add(new Run("Version " + _installedVersion + " \u2014 "));
			var link = new Hyperlink(new Run("update " + availableVersion + " available"))
			{
				ToolTip = "Open the latest release download page",
			};
			link.Click += OpenLatestRelease_OnClick;
			VersionValue.Inlines.Add(link);
		}

		private static void OpenLatestRelease_OnClick(object sender, RoutedEventArgs e)
		{
			OpenPage(VersionChecker.LatestReleasePageUri.AbsoluteUri);
		}

		internal static BitmapFrame LoadImage(string resource)
		{
			using var stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream(resource);
			return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
		}

		private void DonateButton_OnClick(object sender, RoutedEventArgs e)
		{
			new AboutWindow(this, _installedVersion).ShowDialog();
		}

		internal static void OpenPage(string url)
		{
			try
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = url,
					UseShellExecute = true,
				});
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Could not open page: " + ex.GetType().Name + ": " + ex.Message);
			}
		}

		private void LoadSettingsIntoControls()
		{
			_loading = true;
			ActivationMouseButtonComboBox.SelectedItem = _settings.ActivationMouseButton;
			ActivationModifierKeyComboBox.SelectedItem = _settings.ActivationModifierKey;
			NumberSeparatorComboBox.SelectedItem = Array.Find(_separatorChoices, x => x.Value == _settings.NumberSeparator) ?? _separatorChoices[0];
			StrongestMetricComboBox.SelectedItem = Array.Find(_strongestMetricChoices, x => x.Value == _settings.StrongestMetric) ?? _strongestMetricChoices[2];
			SelectedCardOverlayEnabledCheckBox.IsChecked = _settings.SelectedCardOverlayEnabled;
			LockOverlayPositionsCheckBox.IsChecked = _settings.LockOverlayPositions;
			HideCardImageCheckBox.IsChecked = _settings.HideCardImage;
			BackgroundBehindDetailsOnlyCheckBox.IsChecked = _settings.BackgroundBehindDetailsOnly;
			StrongestOverlayEnabledCheckBox.IsChecked = _settings.StrongestOverlayEnabled;
			StrongestUpdateDuringCombatCheckBox.IsChecked = _settings.StrongestUpdateDuringCombat;
			MvpMinimumEnabledCheckBox.IsChecked = _settings.StrongestMinimumEnabled;
			MvpMinimumValueTextBox.Text = _settings.StrongestMinimumValue.ToString(CultureInfo.InvariantCulture);
			MvpHideCardImageCheckBox.IsChecked = _settings.StrongestHideCardImage;
			MvpBackgroundBehindDetailsOnlyCheckBox.IsChecked = _settings.StrongestBackgroundBehindDetailsOnly;
			MvpShowLabelCheckBox.IsChecked = _settings.StrongestShowLabel;
			MvpChangeAnimationCheckBox.IsChecked = _settings.StrongestChangeAnimationEnabled;
			AutoCloseSlider.Value = _settings.AutoCloseSeconds;
			OpacitySlider.Value = _settings.Opacity * 100;
			BackgroundOpacitySlider.Value = _settings.BackgroundOpacity * 100;
			ScaleSlider.Value = _settings.Scale * 100;
			MvpOpacitySlider.Value = _settings.StrongestOpacity * 100;
			MvpBackgroundOpacitySlider.Value = _settings.StrongestBackgroundOpacity * 100;
			MvpScaleSlider.Value = _settings.StrongestScale * 100;
			MvpRefreshIntervalSlider.Value = _settings.StrongestRefreshSeconds;
			_loading = false;
			UpdateLabels();
		}

		private void ActivationMouseButtonComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
		{
			if(_loading)
				return;
			if(ActivationMouseButtonComboBox.SelectedItem is string value)
				_settings.ActivationMouseButton = value;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void ActivationModifierKeyComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
		{
			if(_loading)
				return;
			if(ActivationModifierKeyComboBox.SelectedItem is string value)
				_settings.ActivationModifierKey = value;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void NumberSeparatorComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
		{
			if(_loading)
				return;
			if(NumberSeparatorComboBox.SelectedItem is NumberSeparatorChoice choice)
				_settings.NumberSeparator = choice.Value;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void AutoCloseSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.AutoCloseSeconds = AutoCloseSlider.Value;
			ApplyChangedSettings();
		}

		private void OpacitySlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.Opacity = OpacitySlider.Value / 100;
			ApplyChangedSettings();
		}

		private void ScaleSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.Scale = ScaleSlider.Value / 100;
			ApplyChangedSettings();
		}

		private void BackgroundOpacitySlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.BackgroundOpacity = BackgroundOpacitySlider.Value / 100;
			ApplyChangedSettings();
		}

		private void HideCardImageCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.HideCardImage = HideCardImageCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void BackgroundBehindDetailsOnlyCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.BackgroundBehindDetailsOnly = BackgroundBehindDetailsOnlyCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void SelectedCardOverlayEnabledCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.SelectedCardOverlayEnabled = SelectedCardOverlayEnabledCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void LockOverlayPositionsCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.LockOverlayPositions = LockOverlayPositionsCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void StrongestOverlayEnabledCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestOverlayEnabled = StrongestOverlayEnabledCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void StrongestMetricComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
		{
			if(_loading)
				return;
			if(StrongestMetricComboBox.SelectedItem is StrongestMetricChoice choice)
				_settings.StrongestMetric = choice.Value;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void StrongestUpdateDuringCombatCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestUpdateDuringCombat = StrongestUpdateDuringCombatCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void MvpRefreshIntervalSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.StrongestRefreshSeconds = MvpRefreshIntervalSlider.Value;
			ApplyChangedSettings();
		}

		private void MvpMinimumEnabledCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestMinimumEnabled = MvpMinimumEnabledCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void MvpMinimumValueTextBox_OnLostFocus(object sender, RoutedEventArgs e)
		{
			CommitMvpMinimumValue();
		}

		private void MvpMinimumValueTextBox_OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
		{
			if(_loading || !TryReadMvpMinimumValue(out var value) || _settings.StrongestMinimumValue == value)
				return;
			_settings.StrongestMinimumValue = value;
			ApplyChangedSettings();
		}

		private void MvpMinimumValueTextBox_OnPreviewKeyDown(object sender, KeyEventArgs e)
		{
			if(e.Key != Key.Enter)
				return;
			CommitMvpMinimumValue();
			e.Handled = true;
		}

		private void CommitMvpMinimumValue()
		{
			if(_loading)
				return;
			if(!TryReadMvpMinimumValue(out var value))
			{
				MvpMinimumValueTextBox.Text = _settings.StrongestMinimumValue.ToString(CultureInfo.InvariantCulture);
				SaveIfDirty();
				return;
			}
			if(_settings.StrongestMinimumValue == value)
			{
				SaveIfDirty();
				return;
			}
			_settings.StrongestMinimumValue = value;
			MvpMinimumValueTextBox.Text = value.ToString(CultureInfo.InvariantCulture);
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private bool TryReadMvpMinimumValue(out long value)
		{
			var normalized = (MvpMinimumValueTextBox.Text ?? string.Empty)
				.Replace(" ", string.Empty)
				.Replace(".", string.Empty)
				.Replace(",", string.Empty);
			return long.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out value)
			       && value >= 0
			       && value <= PluginSettings.MaximumDisplayedStat;
		}

		private void MvpOpacitySlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.StrongestOpacity = MvpOpacitySlider.Value / 100;
			ApplyChangedSettings();
		}

		private void MvpBackgroundOpacitySlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.StrongestBackgroundOpacity = MvpBackgroundOpacitySlider.Value / 100;
			ApplyChangedSettings();
		}

		private void MvpScaleSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
		{
			if(_loading)
				return;
			_settings.StrongestScale = MvpScaleSlider.Value / 100;
			ApplyChangedSettings();
		}

		private void MvpHideCardImageCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestHideCardImage = MvpHideCardImageCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void MvpBackgroundBehindDetailsOnlyCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestBackgroundBehindDetailsOnly = MvpBackgroundBehindDetailsOnlyCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void MvpShowLabelCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestShowLabel = MvpShowLabelCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void MvpChangeAnimationCheckBox_OnChanged(object sender, RoutedEventArgs e)
		{
			if(_loading)
				return;
			_settings.StrongestChangeAnimationEnabled = MvpChangeAnimationCheckBox.IsChecked == true;
			ApplyChangedSettings();
			SaveIfDirty();
		}

		private void Slider_OnInteractionComplete(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
		}

		private void ResetPositionButton_OnClick(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
			_resetPosition();
		}

		private void ResetStrongestPositionButton_OnClick(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
			_resetStrongestPosition();
		}

		private void ResetAllSettingsButton_OnClick(object sender, RoutedEventArgs e)
		{
			var result = MessageBox.Show(
				this,
				"Reset all plugin settings and overlay positions?",
				"Show Card Stats",
				MessageBoxButton.YesNo,
				MessageBoxImage.Question);
			if(result != MessageBoxResult.Yes)
				return;

			_settings.ResetToDefaults();
			LoadSettingsIntoControls();
			_apply();
			_resetAllPositions();
			_settings.Save();
			_dirty = false;
		}

		private void CloseButton_OnClick(object sender, RoutedEventArgs e)
		{
			Close();
		}

		private void SettingsWindow_OnLoaded(object sender, RoutedEventArgs e)
		{
			var availableWidth = Math.Max(MinWidth, SystemParameters.WorkArea.Width - 24);
			var availableHeight = Math.Max(MinHeight, SystemParameters.WorkArea.Height - 24);
			MaxWidth = availableWidth;
			MaxHeight = availableHeight;
			Width = Math.Min(DefaultWindowWidth, availableWidth);
			Height = Math.Min(DefaultWindowHeight, availableHeight);
		}

		protected override void OnClosed(EventArgs e)
		{
			_closed = true;
			var cancellation = _updateCheckCancellation;
			_updateCheckCancellation = null;
			cancellation?.Cancel();
			SaveIfDirty();
			base.OnClosed(e);
		}

		private void ApplyChangedSettings()
		{
			_settings.Normalize();
			_dirty = true;
			UpdateLabels();
			_apply();
		}

		private void SaveIfDirty()
		{
			if(!_dirty)
				return;
			_settings.Normalize();
			_settings.SaveDeferred();
			_dirty = false;
		}

		private void UpdateLabels()
		{
			AutoCloseValue.Text = _settings.AutoCloseSeconds <= 0 ? "Off" : $"{_settings.AutoCloseSeconds:0}s";
			OpacityValue.Text = $"{_settings.Opacity * 100:0}%";
			BackgroundOpacityValue.Text = $"{_settings.BackgroundOpacity * 100:0}%";
			ScaleValue.Text = $"{_settings.Scale * 100:0}%";
			MvpOpacityValue.Text = $"{_settings.StrongestOpacity * 100:0}%";
			MvpBackgroundOpacityValue.Text = $"{_settings.StrongestBackgroundOpacity * 100:0}%";
			MvpScaleValue.Text = $"{_settings.StrongestScale * 100:0}%";
			MvpRefreshIntervalValue.Text = $"{_settings.StrongestRefreshSeconds:0}s";
		}

	}
}
