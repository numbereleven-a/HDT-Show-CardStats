using System;
using System.Windows;
using System.Windows.Input;

namespace ShowCardStats
{
	public partial class BigStatsOverlayWindow : Window
	{
		private readonly PluginSettings _settings;
		private readonly Action _manualClose;

		public BigStatsOverlayWindow(BigStatsViewModel viewModel, PluginSettings settings, Action manualClose)
		{
			_settings = settings;
			_manualClose = manualClose;
			InitializeComponent();
			DataContext = viewModel;
			Left = settings.Left;
			Top = settings.Top;
			Opacity = Math.Max(0.35, Math.Min(1.0, settings.Opacity));
		}

		public void SavePosition()
		{
			if(double.IsNaN(Left) || double.IsNaN(Top))
				return;
			_settings.Left = Left;
			_settings.Top = Top;
			_settings.Opacity = Opacity;
			_settings.Save();
		}

		private void Root_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
		{
			if(e.ButtonState != MouseButtonState.Pressed)
				return;
			try
			{
				DragMove();
				SavePosition();
			}
			catch(InvalidOperationException)
			{
			}
		}

		private void Window_OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
		{
			e.Handled = true;
			_manualClose();
		}
	}
}
