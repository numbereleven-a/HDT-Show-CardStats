using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Hearthstone_Deck_Tracker;
using FormsScreen = System.Windows.Forms.Screen;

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
		private readonly Action? _onDragStarted;
		private readonly Action? _onDragEnded;
		private HwndSource? _hwndSource;
		private bool _allowPermanentClose;
		private bool _ensureVisiblePending;
		private int _refreshAnimationId;
		public bool PositionLocked { get; set; }

		public BigStatsOverlayWindow(
			BigStatsViewModel viewModel,
			PluginSettings settings,
			bool useStrongestPosition,
			Action activationAction,
			Action closeRequested,
			Func<MouseButton, bool> isManualCloseButton,
			Func<bool> isManualCloseModifierDown,
			Action? onDragStarted = null,
			Action? onDragEnded = null)
		{
			_viewModel = viewModel;
			_settings = settings;
			_useStrongestPosition = useStrongestPosition;
			_activationAction = activationAction;
			_closeRequested = closeRequested;
			_isManualCloseButton = isManualCloseButton;
			_isManualCloseModifierDown = isManualCloseModifierDown;
			_onDragStarted = onDragStarted;
			_onDragEnded = onDragEnded;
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
			User32.SetWindowExStyle(handle, User32.WsExNoActivate | User32.WsExToolWindow);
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
			const double epsilon = 0.001;
			if(_useStrongestPosition)
			{
				if(Math.Abs(_settings.StrongestLeft - Left) < epsilon
				   && Math.Abs(_settings.StrongestTop - Top) < epsilon
				   && Math.Abs(_settings.StrongestOpacity - Opacity) < epsilon)
					return;
				_settings.StrongestLeft = Left;
				_settings.StrongestTop = Top;
				_settings.StrongestOpacity = Opacity;
			}
			else
			{
				if(Math.Abs(_settings.Left - Left) < epsilon
				   && Math.Abs(_settings.Top - Top) < epsilon
				   && Math.Abs(_settings.Opacity - Opacity) < epsilon)
					return;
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
			var corrected = OverlayPositionPolicy.EnsureVisible(
				new Rect(Left, Top, width, height),
				GetMonitorWorkAreas(),
				minimumVisibleArea);
			if(Math.Abs(corrected.X - Left) < 0.5 && Math.Abs(corrected.Y - Top) < 0.5)
				return;
			Left = corrected.X;
			Top = corrected.Y;
			SavePosition();
		}

		public void ScheduleEnsureVisible()
		{
			if(_ensureVisiblePending || !IsLoaded || !IsVisible)
				return;
			_ensureVisiblePending = true;
			Dispatcher.BeginInvoke(new Action(() =>
			{
				_ensureVisiblePending = false;
				if(IsLoaded && IsVisible)
					EnsureVisible();
			}), System.Windows.Threading.DispatcherPriority.Loaded);
		}

		private IReadOnlyList<Rect> GetMonitorWorkAreas()
		{
			var transform = _hwndSource?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
			return FormsScreen.AllScreens.Select(screen =>
			{
				var area = screen.WorkingArea;
				var topLeft = transform.Transform(new Point(area.Left, area.Top));
				var bottomRight = transform.Transform(new Point(area.Right, area.Bottom));
				return new Rect(topLeft, bottomRight);
			}).ToList();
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
			_onDragStarted?.Invoke();
			try
			{
				DragMove();
				SavePosition();
			}
			catch(InvalidOperationException)
			{
			}
			finally
			{
				_onDragEnded?.Invoke();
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
