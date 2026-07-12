using System;
using System.Reflection;
using System.Windows;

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

		private readonly PluginSettings _settings;
		private readonly Action _apply;
		private readonly Action _resetPosition;
		private bool _loading = true;
		private bool _dirty;
		private const double DefaultWindowHeight = 610;

		public SettingsWindow(PluginSettings settings, Action apply, Action resetPosition)
		{
			_settings = settings;
			_apply = apply;
			_resetPosition = resetPosition;
			InitializeComponent();
			ActivationMouseButtonComboBox.ItemsSource = new[] { "Right", "Middle", "XButton1", "XButton2" };
			ActivationModifierKeyComboBox.ItemsSource = new[] { "None", "Ctrl", "Shift", "Alt" };
			var separatorChoices = new[]
			{
				new NumberSeparatorChoice(PluginSettings.SeparatorNone, "None (2147483647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorDot, "Dot (2.147.483.647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorComma, "Comma (2,147,483,647)"),
				new NumberSeparatorChoice(PluginSettings.SeparatorSpace, "Space (2 147 483 647)"),
			};
			NumberSeparatorComboBox.ItemsSource = separatorChoices;
			ActivationMouseButtonComboBox.SelectedItem = settings.ActivationMouseButton;
			ActivationModifierKeyComboBox.SelectedItem = settings.ActivationModifierKey;
			NumberSeparatorComboBox.SelectedItem = Array.Find(separatorChoices, x => x.Value == settings.NumberSeparator) ?? separatorChoices[0];
			HideCardImageCheckBox.IsChecked = settings.HideCardImage;
			AutoCloseSlider.Value = settings.AutoCloseSeconds;
			OpacitySlider.Value = settings.Opacity * 100;
			BackgroundOpacitySlider.Value = settings.BackgroundOpacity * 100;
			ScaleSlider.Value = settings.Scale * 100;
			VersionValue.Text = "Version " + GetDisplayVersion();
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

		private void Slider_OnInteractionComplete(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
		}

		private void ResetPositionButton_OnClick(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
			_resetPosition();
		}

		private void CloseButton_OnClick(object sender, RoutedEventArgs e)
		{
			Close();
		}

		private void SettingsWindow_OnLoaded(object sender, RoutedEventArgs e)
		{
			var availableHeight = Math.Max(200, SystemParameters.WorkArea.Height - 24);
			MaxHeight = availableHeight;
			Height = Math.Min(DefaultWindowHeight, availableHeight);
		}

		protected override void OnClosed(EventArgs e)
		{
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
			_settings.Save();
			_dirty = false;
		}

		private void UpdateLabels()
		{
			AutoCloseValue.Text = _settings.AutoCloseSeconds <= 0 ? "Off" : $"{_settings.AutoCloseSeconds:0}s";
			OpacityValue.Text = $"{_settings.Opacity * 100:0}%";
			BackgroundOpacityValue.Text = $"{_settings.BackgroundOpacity * 100:0}%";
			ScaleValue.Text = $"{_settings.Scale * 100:0}%";
		}

		private static string GetDisplayVersion()
			=> typeof(Plugin).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
			   ?? typeof(Plugin).Assembly.GetName().Version?.ToString()
			   ?? "1.5";
	}
}
