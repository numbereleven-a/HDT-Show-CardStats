using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace ShowCardStats
{
	public partial class BigStatsOverlayWindow : Window
	{
		private const int WmMouseActivate = 0x0021;
		private const int MaNoActivate = 3;
		private readonly PluginSettings _settings;
		private readonly Action _manualClose;
		private readonly Func<MouseButton, bool> _isManualCloseButton;
		private readonly Func<bool> _isManualCloseModifierDown;
		private HwndSource? _hwndSource;
		private bool _allowPermanentClose;

		public BigStatsOverlayWindow(
			BigStatsViewModel viewModel,
			PluginSettings settings,
			Action manualClose,
			Func<MouseButton, bool> isManualCloseButton,
			Func<bool> isManualCloseModifierDown)
		{
			_settings = settings;
			_manualClose = manualClose;
			_isManualCloseButton = isManualCloseButton;
			_isManualCloseModifierDown = isManualCloseModifierDown;
			InitializeComponent();
			DataContext = viewModel;
			Left = settings.Left;
			Top = settings.Top;
			Opacity = Math.Max(0.35, Math.Min(1.0, settings.Opacity));
		}

		protected override void OnSourceInitialized(EventArgs e)
		{
			base.OnSourceInitialized(e);
			var handle = new WindowInteropHelper(this).Handle;
			_hwndSource = HwndSource.FromHwnd(handle);
			_hwndSource?.AddHook(WindowProc);
		}

		private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
		{
			if(msg == WmMouseActivate)
			{
				handled = true;
				return new IntPtr(MaNoActivate);
			}
			return IntPtr.Zero;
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

		public void EnsureVisible()
		{
			const double minimumVisibleArea = 24;
			UpdateLayout();
			var width = Math.Max(ActualWidth, minimumVisibleArea);
			var height = Math.Max(ActualHeight, minimumVisibleArea);
			var screenLeft = SystemParameters.VirtualScreenLeft;
			var screenTop = SystemParameters.VirtualScreenTop;
			var screenRight = screenLeft + SystemParameters.VirtualScreenWidth;
			var screenBottom = screenTop + SystemParameters.VirtualScreenHeight;
			var correctedLeft = Math.Max(screenLeft - width + minimumVisibleArea, Math.Min(Left, screenRight - minimumVisibleArea));
			var correctedTop = Math.Max(screenTop - height + minimumVisibleArea, Math.Min(Top, screenBottom - minimumVisibleArea));
			if(Math.Abs(correctedLeft - Left) < 0.5 && Math.Abs(correctedTop - Top) < 0.5)
				return;
			Left = correctedLeft;
			Top = correctedTop;
			SavePosition();
		}

		public void ClosePermanently()
		{
			_allowPermanentClose = true;
			Close();
		}

		protected override void OnClosing(CancelEventArgs e)
		{
			if(!_allowPermanentClose)
			{
				e.Cancel = true;
				_manualClose();
			}
			base.OnClosing(e);
		}

		protected override void OnClosed(EventArgs e)
		{
			if(_hwndSource != null)
			{
				_hwndSource.RemoveHook(WindowProc);
				_hwndSource = null;
			}
			base.OnClosed(e);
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

		private void Window_OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
		{
			if(!_isManualCloseButton(e.ChangedButton) || !_isManualCloseModifierDown())
				return;
			e.Handled = true;
			_manualClose();
		}
	}
}
