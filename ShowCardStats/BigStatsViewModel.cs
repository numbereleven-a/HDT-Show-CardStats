using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hearthstone_Deck_Tracker.Utility.Assets;

namespace ShowCardStats
{
	public sealed class BigStatsViewModel : INotifyPropertyChanged, IDisposable
	{
		private const double FullCardVisibleHeightRatio = 347.0 / 388.0;
		private const double WhitePortraitColumnRatio = 0.98;
		private const byte WhitePortraitChannelThreshold = 235;
		private ImageSource? _cardImage;
		private string _overlayLabel = string.Empty;
		private string _cardName = "Unknown";
		private string _attack = "Unknown";
		private string _health = "Unknown";
		private double _fontSize = 30;
		private double _scale = 1.0;
		private double _backgroundOpacity = 0.9;
		private bool _backgroundBehindDetailsOnly;
		private int _imageRequestId;
		private int _disposed;
		private bool _showCardImage = true;
		private string _numberSeparator = PluginSettings.SeparatorNone;
		private long _currentAttack;
		private long _currentHealth;
		private bool _hasCurrentStats;
		private Hearthstone_Deck_Tracker.Hearthstone.Card? _currentCard;
		private Hearthstone_Deck_Tracker.Hearthstone.Card? _imageRequestCard;

		public event PropertyChangedEventHandler? PropertyChanged;

		private bool IsDisposed => Volatile.Read(ref _disposed) != 0;

		public ImageSource? CardImage
		{
			get => _cardImage;
			private set => SetField(ref _cardImage, value);
		}

		public string OverlayLabel
		{
			get => _overlayLabel;
			set
			{
				if(SetField(ref _overlayLabel, value ?? string.Empty))
					OnPropertyChanged(nameof(OverlayLabelVisibility));
			}
		}

		public Visibility OverlayLabelVisibility => string.IsNullOrEmpty(OverlayLabel) ? Visibility.Collapsed : Visibility.Visible;

		public string CardName
		{
			get => _cardName;
			private set => SetField(ref _cardName, value);
		}

		public string Attack
		{
			get => _attack;
			private set => SetField(ref _attack, value);
		}

		public string Health
		{
			get => _health;
			private set => SetField(ref _health, value);
		}

		public double FontSize
		{
			get => _fontSize;
			set => SetField(ref _fontSize, value);
		}

		public double Scale
		{
			get => _scale;
			set => SetField(ref _scale, value);
		}

		public double BackgroundOpacity
		{
			get => _backgroundOpacity;
			set
			{
				if(SetField(ref _backgroundOpacity, value))
				{
					OnPropertyChanged(nameof(BackgroundBrush));
					OnPropertyChanged(nameof(BorderBrush));
					OnPropertyChanged(nameof(RootBackgroundBrush));
					OnPropertyChanged(nameof(RootBorderBrush));
					OnPropertyChanged(nameof(DetailsBackgroundBrush));
					OnPropertyChanged(nameof(DetailsBorderBrush));
				}
			}
		}

		public bool BackgroundBehindDetailsOnly
		{
			get => _backgroundBehindDetailsOnly;
			set
			{
				if(!SetField(ref _backgroundBehindDetailsOnly, value))
					return;
				OnPropertyChanged(nameof(RootBackgroundBrush));
				OnPropertyChanged(nameof(RootBorderBrush));
				OnPropertyChanged(nameof(DetailsBackgroundBrush));
				OnPropertyChanged(nameof(DetailsBorderBrush));
			}
		}

		public bool ShowCardImage
		{
			get => _showCardImage;
			set
			{
				if(!SetField(ref _showCardImage, value))
					return;
				OnPropertyChanged(nameof(CardImageVisibility));
				if(_showCardImage)
					SetCardImage(_currentCard);
				else
					ClearCardImage();
			}
		}

		public Visibility CardImageVisibility => ShowCardImage ? Visibility.Visible : Visibility.Collapsed;

		public string NumberSeparator
		{
			get => _numberSeparator;
			set
			{
				var normalized = PluginSettings.CanonicalizeNumberSeparator(value);
				if(string.Equals(_numberSeparator, normalized, StringComparison.Ordinal))
					return;
				_numberSeparator = normalized;
				UpdateFormattedStats();
			}
		}

		public Brush BackgroundBrush
		{
			get
			{
				var alpha = (byte)(System.Math.Max(0, System.Math.Min(1, BackgroundOpacity)) * 255);
				return new SolidColorBrush(Color.FromArgb(alpha, 21, 22, 26));
			}
		}

		public Brush BorderBrush
		{
			get
			{
				var alpha = (byte)(System.Math.Max(0, System.Math.Min(1, BackgroundOpacity)) * 128);
				return new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255));
			}
		}

		public Brush RootBackgroundBrush => BackgroundBehindDetailsOnly ? Brushes.Transparent : BackgroundBrush;
		public Brush RootBorderBrush => BackgroundBehindDetailsOnly ? Brushes.Transparent : BorderBrush;
		public Brush DetailsBackgroundBrush => BackgroundBehindDetailsOnly ? BackgroundBrush : Brushes.Transparent;
		public Brush DetailsBorderBrush => BackgroundBehindDetailsOnly ? BorderBrush : Brushes.Transparent;

		public void Update(ResolvedStats stats, string numberSeparator, bool showCardImage)
		{
			if(IsDisposed)
				return;
			CardName = stats.Card?.LocalizedName ?? stats.Card?.Name ?? stats.CardId ?? "Unknown";
			_currentAttack = stats.Attack;
			_currentHealth = stats.Health;
			_hasCurrentStats = true;
			_numberSeparator = PluginSettings.CanonicalizeNumberSeparator(numberSeparator);
			_currentCard = stats.Card;
			var visibilityChanged = ShowCardImage != showCardImage;
			ShowCardImage = showCardImage;
			if(!visibilityChanged)
			{
				if(ShowCardImage && !HasImageRequestFor(stats.Card))
					SetCardImage(stats.Card);
				else if(!ShowCardImage)
					ClearCardImage();
			}
			UpdateFormattedStats();
		}

		private void UpdateFormattedStats()
		{
			if(!_hasCurrentStats || IsDisposed)
				return;
			Attack = StatsFormatter.Format(_currentAttack, _numberSeparator);
			Health = StatsFormatter.Format(_currentHealth, _numberSeparator);
		}

		private void ClearCardImage()
		{
			Interlocked.Increment(ref _imageRequestId);
			_imageRequestCard = null;
			CardImage = null;
		}

		private bool HasImageRequestFor(Hearthstone_Deck_Tracker.Hearthstone.Card? card)
		{
			if(ReferenceEquals(_imageRequestCard, card))
				return true;
			if(_imageRequestCard == null || card == null || string.IsNullOrEmpty(_imageRequestCard.Id))
				return false;
			return string.Equals(_imageRequestCard.Id, card.Id, StringComparison.Ordinal);
		}

		private void SetCardImage(Hearthstone_Deck_Tracker.Hearthstone.Card? card)
		{
			if(IsDisposed)
				return;
			_imageRequestCard = card;
			var requestId = Interlocked.Increment(ref _imageRequestId);
			if(card == null)
			{
				CardImage = null;
				return;
			}

			var portrait = AssetDownloaders.cardPortraitDownloader?.TryGetAssetData(card);
			if(portrait != null)
			{
				var preparedPortrait = PreparePortraitImage(portrait);
				if(preparedPortrait != null)
					CardImage = preparedPortrait;
				_ = ObserveAsync(LoadFullCardImageAsync(card, requestId));
				return;
			}

			var fullImage = AssetDownloaders.cardImageDownloader?.TryGetAssetData(card);
			if(fullImage != null)
			{
				var preparedFullImage = PrepareFullCardImage(fullImage);
				if(preparedFullImage != null)
					CardImage = preparedFullImage;
				return;
			}

			var placeholder = PreparePortraitImage(AssetDownloaders.cardPortraitDownloader?.PlaceholderAsset);
			if(placeholder != null)
				CardImage = placeholder;
			_ = ObserveAsync(LoadPortraitThenFullCardImageAsync(card, requestId));
		}

		private async Task LoadPortraitThenFullCardImageAsync(Hearthstone_Deck_Tracker.Hearthstone.Card card, int requestId)
		{
			if(IsDisposed)
				return;
			var portrait = AssetDownloaders.cardPortraitDownloader == null
				? null
				: await AssetDownloaders.cardPortraitDownloader.GetAssetData(card);
			if(IsDisposed || requestId != _imageRequestId)
				return;
			if(portrait == null)
			{
				await LoadFullCardImageAsync(card, requestId);
				return;
			}
			var frozenPortrait = PreparePortraitImage(portrait);
			if(frozenPortrait != null)
				await SetImageOnUiAsync(frozenPortrait, requestId);
			await LoadFullCardImageAsync(card, requestId);
		}

		private async Task LoadFullCardImageAsync(Hearthstone_Deck_Tracker.Hearthstone.Card card, int requestId)
		{
			if(IsDisposed)
				return;
			var fullImage = AssetDownloaders.cardImageDownloader == null
				? null
				: await AssetDownloaders.cardImageDownloader.GetAssetData(card);
			if(fullImage == null || IsDisposed || requestId != _imageRequestId)
				return;
			var frozenFullImage = PrepareFullCardImage(fullImage);
			if(frozenFullImage != null)
				await SetImageOnUiAsync(frozenFullImage, requestId);
		}

		private async Task SetImageOnUiAsync(ImageSource? image, int requestId)
		{
			if(IsDisposed || requestId != _imageRequestId)
				return;
			var dispatcher = Application.Current?.Dispatcher;
			if(dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
				return;
			await dispatcher.InvokeAsync(() =>
			{
				if(!IsDisposed && requestId == _imageRequestId)
					CardImage = image;
			});
		}

		private static async Task ObserveAsync(Task task)
		{
			try
			{
				await task;
			}
			catch(Exception ex)
			{
				Diagnostics.Warn("Card image loading failed: " + ex);
			}
		}

		public void Dispose()
		{
			if(Interlocked.Exchange(ref _disposed, 1) != 0)
				return;
			Interlocked.Increment(ref _imageRequestId);
			_currentCard = null;
			_imageRequestCard = null;
			CardImage = null;
		}

		private static ImageSource? FreezeIfPossible(ImageSource? image)
		{
			if(image is Freezable freezable)
			{
				try
				{
					if(freezable.CanFreeze && !freezable.IsFrozen)
						freezable.Freeze();
				}
				catch(InvalidOperationException)
				{
				}
			}
			return image;
		}

		private static ImageSource? PrepareFullCardImage(ImageSource? image)
		{
			var frozenImage = FreezeIfPossible(image);
			if(!(frozenImage is BitmapSource bitmap))
				return frozenImage;

			try
			{
				var width = bitmap.PixelWidth;
				var height = bitmap.PixelHeight;
				if(width <= 0 || height <= 0)
					return frozenImage;
				var cropHeight = (int)Math.Round(height * FullCardVisibleHeightRatio);
				if(cropHeight <= 0 || cropHeight >= height)
					return frozenImage;
				return FreezeIfPossible(new CroppedBitmap(bitmap, new Int32Rect(0, 0, width, cropHeight)));
			}
			catch(ArgumentException)
			{
				return frozenImage;
			}
			catch(InvalidOperationException)
			{
				return null;
			}
		}

		private static ImageSource? PreparePortraitImage(ImageSource? image)
		{
			var frozenImage = FreezeIfPossible(image);
			if(!(frozenImage is BitmapSource bitmap))
				return frozenImage;

			try
			{
				if(bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0)
					return frozenImage;
				var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
				var width = converted.PixelWidth;
				var height = converted.PixelHeight;
				var stride = width * 4;
				var pixels = new byte[stride * height];
				converted.CopyPixels(pixels, stride, 0);

				var maximumBorderWidth = Math.Max(1, width / 4);
				var left = 0;
				while(left < maximumBorderWidth && IsWhitePortraitColumn(pixels, stride, height, left))
					left++;

				var right = width - 1;
				while(right >= width - maximumBorderWidth && IsWhitePortraitColumn(pixels, stride, height, right))
					right--;

				if(right < left)
					return frozenImage;

				var maximumBorderHeight = Math.Max(1, height / 4);
				var top = 0;
				while(top < maximumBorderHeight && IsWhitePortraitRow(pixels, stride, left, right, top))
					top++;

				var bottom = height - 1;
				while(bottom >= height - maximumBorderHeight && IsWhitePortraitRow(pixels, stride, left, right, bottom))
					bottom--;

				if(bottom < top)
					return frozenImage;
				if(left == 0 && right == width - 1 && top == 0 && bottom == height - 1)
					return frozenImage;

				return FreezeIfPossible(new CroppedBitmap(bitmap, new Int32Rect(left, top, right - left + 1, bottom - top + 1)));
			}
			catch(ArgumentException)
			{
				return frozenImage;
			}
			catch(InvalidOperationException)
			{
				return null;
			}
		}

		private static bool IsWhitePortraitColumn(byte[] pixels, int stride, int height, int x)
		{
			var whitePixels = 0;
			var requiredWhitePixels = (int)Math.Ceiling(height * WhitePortraitColumnRatio);
			for(var y = 0; y < height; y++)
			{
				var offset = y * stride + x * 4;
				var blue = pixels[offset];
				var green = pixels[offset + 1];
				var red = pixels[offset + 2];
				if(red >= WhitePortraitChannelThreshold
				   && green >= WhitePortraitChannelThreshold
				   && blue >= WhitePortraitChannelThreshold)
					whitePixels++;

				if(whitePixels + height - y - 1 < requiredWhitePixels)
					return false;
			}
			return whitePixels >= requiredWhitePixels;
		}

		private static bool IsWhitePortraitRow(byte[] pixels, int stride, int left, int right, int y)
		{
			var width = right - left + 1;
			var whitePixels = 0;
			var requiredWhitePixels = (int)Math.Ceiling(width * WhitePortraitColumnRatio);
			for(var x = left; x <= right; x++)
			{
				var offset = y * stride + x * 4;
				var blue = pixels[offset];
				var green = pixels[offset + 1];
				var red = pixels[offset + 2];
				if(red >= WhitePortraitChannelThreshold
				   && green >= WhitePortraitChannelThreshold
				   && blue >= WhitePortraitChannelThreshold)
					whitePixels++;

				if(whitePixels + right - x < requiredWhitePixels)
					return false;
			}
			return whitePixels >= requiredWhitePixels;
		}

		private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
		{
			if(Equals(field, value))
				return false;
			field = value;
			OnPropertyChanged(propertyName);
			return true;
		}

		private void OnPropertyChanged(string? propertyName)
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}
	}
}
