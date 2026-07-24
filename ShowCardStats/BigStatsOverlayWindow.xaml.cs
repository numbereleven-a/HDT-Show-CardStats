using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;

namespace ShowCardStats
{
	public partial class BigStatsOverlayWindow : Window
	{
		private const int WmMouseActivate = 0x0021;
		private const int MaNoActivate = 3;
		private readonly BigStatsViewModel _viewModel;
		private readonly PluginSettings _settings;
		private readonly bool _useStrongestPosition;
		private readonly Action _activationAction;
		private readonly Action _closeRequested;
		private readonly Func<MouseButton, bool> _isManualCloseButton;
		private readonly Func<bool> _isManualCloseModifierDown;
		private HwndSource? _hwndSource;
		private bool _allowPermanentClose;
		private int _refreshAnimationId;
		public bool PositionLocked { get; set; }

		public BigStatsOverlayWindow(
			BigStatsViewModel viewModel,
			PluginSettings settings,
			bool useStrongestPosition,
			Action activationAction,
			Action closeRequested,
			Func<MouseButton, bool> isManualCloseButton,
			Func<bool> isManualCloseModifierDown)
		{
			_viewModel = viewModel;
			_settings = settings;
			_useStrongestPosition = useStrongestPosition;
			_activationAction = activationAction;
			_closeRequested = closeRequested;
			_isManualCloseButton = isManualCloseButton;
			_isManualCloseModifierDown = isManualCloseModifierDown;
			InitializeComponent();
			DataContext = viewModel;
			Left = useStrongestPosition ? settings.StrongestLeft : settings.Left;
			Top = useStrongestPosition ? settings.StrongestTop : settings.Top;
			var opacity = useStrongestPosition ? settings.StrongestOpacity : settings.Opacity;
			Opacity = Math.Max(0.35, Math.Min(1.0, opacity));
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
			if(_useStrongestPosition)
			{
				_settings.StrongestLeft = Left;
				_settings.StrongestTop = Top;
				_settings.StrongestOpacity = Opacity;
			}
			else
			{
				_settings.Left = Left;
				_settings.Top = Top;
				_settings.Opacity = Opacity;
			}
			_settings.SaveDeferred();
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

		public void PlayRefreshAnimation()
		{
			var animationId = ++_refreshAnimationId;
			RefreshRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
			RefreshGlyph.BeginAnimation(OpacityProperty, null);
			RefreshRotation.Angle = 0;
			RefreshGlyph.Opacity = 1;

			var duration = TimeSpan.FromMilliseconds(450);
			var spin = new DoubleAnimation(0, 360, duration)
			{
				EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
			};
			var fade = new DoubleAnimation(1, 0, duration)
			{
				BeginTime = TimeSpan.FromMilliseconds(180),
			};
			fade.Completed += (_, __) =>
			{
				if(animationId == _refreshAnimationId)
					RefreshGlyph.Opacity = 0;
			};
			RefreshRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, spin);
			RefreshGlyph.BeginAnimation(OpacityProperty, fade);
		}

		public void PlayMvpChangedAnimation()
		{
			MvpChangeHighlight.BeginAnimation(OpacityProperty, null);
			MvpDetailsChangeHighlight.BeginAnimation(OpacityProperty, null);
			MvpChangeHighlight.Opacity = 0;
			MvpDetailsChangeHighlight.Opacity = 0;
			var highlight = _viewModel.BackgroundBehindDetailsOnly
				? MvpDetailsChangeHighlight
				: MvpChangeHighlight;
			var pulse = new DoubleAnimationUsingKeyFrames();
			pulse.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
			pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100))));
			pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300))));
			pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420))));
			pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700))));
			highlight.BeginAnimation(OpacityProperty, pulse);
		}

		protected override void OnClosing(CancelEventArgs e)
		{
			base.OnClosing(e);
			if(_allowPermanentClose || Application.Current?.Dispatcher.HasShutdownStarted == true)
				return;
			if(!e.Cancel)
			{
				e.Cancel = true;
				_closeRequested();
			}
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
			if(PositionLocked || e.ButtonState != MouseButtonState.Pressed)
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
			_activationAction();
		}
	}
}
