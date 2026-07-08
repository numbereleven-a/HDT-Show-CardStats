using System;
using System.Reflection;
using System.Windows;

namespace ShowCardStats
{
	public partial class SettingsWindow : Window
	{
		private readonly PluginSettings _settings;
		private readonly Action _apply;
		private bool _loading = true;
		private bool _dirty;

		public SettingsWindow(PluginSettings settings, Action apply)
		{
			_settings = settings;
			_apply = apply;
			InitializeComponent();
			AutoCloseSlider.Value = settings.AutoCloseSeconds;
			OpacitySlider.Value = settings.Opacity * 100;
			BackgroundOpacitySlider.Value = settings.BackgroundOpacity * 100;
			ScaleSlider.Value = settings.Scale * 100;
			VersionValue.Text = "Version " + GetDisplayVersion();
			_loading = false;
			UpdateLabels();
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

		private void Slider_OnInteractionComplete(object sender, RoutedEventArgs e)
		{
			SaveIfDirty();
		}

		private void CloseButton_OnClick(object sender, RoutedEventArgs e)
		{
			Close();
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
			   ?? "1.0";
	}
}
