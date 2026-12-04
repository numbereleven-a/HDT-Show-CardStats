using System;
using System.Collections.Generic;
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
		private sealed class PreparedImageCacheEntry
		{
			public PreparedImageCacheEntry(ImageSource source, ImageSource prepared)
			{
				Source = source;
				Prepared = prepared;
			}

			public ImageSource Source { get; }
			public ImageSource Prepared { get; }
		}

		private const double FullCardVisibleHeightRatio = 347.0 / 388.0;
		private const double WhitePortraitColumnRatio = 0.98;
		private const byte WhitePortraitChannelThreshold = 235;
		private const int MaximumPreparedImageCacheEntries = 64;
		private const int FullImageDownloadAttempts = 3;
		private const int FullImageCachePollAttempts = 6;
		private static readonly TimeSpan FullImageRetryDelay = TimeSpan.FromSeconds(10);
		private const string PlaceholderCacheKey = "placeholder:portrait";
		private static readonly object PreparedImageCacheSync = new object();
		private static readonly Dictionary<string, PreparedImageCacheEntry> PreparedImageCache = new Dictionary<string, PreparedImageCacheEntry>(StringComparer.Ordinal);
		private static readonly Queue<string> PreparedImageCacheOrder = new Queue<string>();
		private ImageSource? _cardImage;
		private string _overlayLabel = string.Empty;
		private string _cardName = "Unknown";
		private string _attack = "Unknown";
		private string _health = "Unknown";
		private double _fontSize = 30;
		private double _scale = 1.0;
		private double _backgroundOpacity = 0.9;
		private Brush? _backgroundBrush;
		private Brush? _borderBrush;
		private bool _backgroundBehindDetailsOnly;
		private int _imageRequestId;
		private CancellationTokenSource? _imageRequestCts;
		private int _disposed;
		private bool _showCardImage = true;
		private string _numberSeparator = PluginSettings.SeparatorNone;
		private long _currentAttack;
		private long _currentHealth;
		private bool _hasCurrentStats;
		private Hearthstone_Deck_Tracker.Hearthstone.Card? _currentCard;
		private string? _currentCardId;
		private bool _currentCardIsPremium;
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
					_backgroundBrush = null;
					_borderBrush = null;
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
					SetCardImage(_currentCard, _currentCardIsPremium);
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
				return _backgroundBrush ??= CreateFrozenBrush(
					Color.FromArgb(OpacityAlpha(255), 21, 22, 26));
			}
		}

		public Brush BorderBrush
		{
			get
			{
				return _borderBrush ??= CreateFrozenBrush(
					Color.FromArgb(OpacityAlpha(128), 255, 255, 255));
			}
		}

		public Brush RootBackgroundBrush => BackgroundBehindDetailsOnly ? Brushes.Transparent : BackgroundBrush;
		public Brush RootBorderBrush => BackgroundBehindDetailsOnly ? Brushes.Transparent : BorderBrush;
		public Brush DetailsBackgroundBrush => BackgroundBehindDetailsOnly ? BackgroundBrush : Brushes.Transparent;
		public Brush DetailsBorderBrush => BackgroundBehindDetailsOnly ? BorderBrush : Brushes.Transparent;

		private byte OpacityAlpha(int maximum)
		{
			return (byte)(System.Math.Max(0, System.Math.Min(1, BackgroundOpacity)) * maximum);
		}

		private static Brush CreateFrozenBrush(Color color)
		{
			var brush = new SolidColorBrush(color);
			brush.Freeze();
			return brush;
		}

		public void Update(ResolvedStats stats, string numberSeparator, bool showCardImage)
		{
			if(IsDisposed)
				return;
			_currentCard = stats.Card;
			_currentCardId = stats.CardId;
			_currentCardIsPremium = stats.IsPremium;
			CardName = FormatCardName(stats.Card, stats.CardId);
			_currentAttack = stats.Attack;
			_currentHealth = stats.Health;
			_hasCurrentStats = true;
			_numberSeparator = PluginSettings.CanonicalizeNumberSeparator(numberSeparator);
			var visibilityChanged = ShowCardImage != showCardImage;
			ShowCardImage = showCardImage;
			if(!visibilityChanged)
			{
				if(ShowCardImage && !HasImageRequestFor(stats.Card, stats.IsPremium))
					SetCardImage(stats.Card, stats.IsPremium);
				else if(!ShowCardImage)
					ClearCardImage();
			}
			UpdateFormattedStats();
		}

		public void Clear()
		{
			if(IsDisposed)
				return;
			ClearCardImage();
			_currentCard = null;
			_currentCardId = null;
			_currentCardIsPremium = false;
			_hasCurrentStats = false;
			_currentAttack = 0;
			_currentHealth = 0;
			CardName = "Unknown";
			Attack = "Unknown";
			Health = "Unknown";
		}

		private static string FormatCardName(Hearthstone_Deck_Tracker.Hearthstone.Card? card, string? cardId)
		{
			if(!string.IsNullOrEmpty(card?.LocalizedName))
				return card!.LocalizedName!;
			if(!string.IsNullOrEmpty(card?.Name))
				return card!.Name!;
			if(!string.IsNullOrEmpty(cardId))
				return cardId!;
			return "Unknown";
		}

		private void UpdateFormattedStats()
		{
			if(!_hasCurrentStats || IsDisposed)
				return;
			Attack = StatsFormatter.Format(_currentAttack, _numberSeparator);
			Health = StatsFormatter.Format(_currentHealth, _numberSeparator);
		}

		public void CancelPendingImageLoad()
		{
			Interlocked.Increment(ref _imageRequestId);
			CancelAndDisposeImageRequestCts();
			_imageRequestCard = null;
		}

		private void ClearCardImage()
		{
			CancelPendingImageLoad();
			CardImage = null;
		}

		private (int RequestId, CancellationToken Token) BeginImageRequest()
		{
			var requestId = Interlocked.Increment(ref _imageRequestId);
			CancelAndDisposeImageRequestCts();
			var cts = new CancellationTokenSource();
			_imageRequestCts = cts;
			return (requestId, cts.Token);
		}

		private void CancelAndDisposeImageRequestCts()
		{
			var previous = Interlocked.Exchange(ref _imageRequestCts, null);
			if(previous == null)
				return;
			try
			{
				previous.Cancel();
			}
			catch(ObjectDisposedException)
			{
			}
			previous.Dispose();
		}

		private bool HasImageRequestFor(Hearthstone_Deck_Tracker.Hearthstone.Card? card, bool isPremium)
		{
			if(ReferenceEquals(_imageRequestCard, card))
				return _imageRequestCard?.BaconTriple == isPremium;
			if(_imageRequestCard == null || card == null || string.IsNullOrEmpty(_imageRequestCard.Id))
				return false;
			return string.Equals(_imageRequestCard.Id, card.Id, StringComparison.Ordinal)
			       && _imageRequestCard.BaconTriple == isPremium;
		}

		private void SetCardImage(Hearthstone_Deck_Tracker.Hearthstone.Card? card, bool isPremium)
		{
			if(IsDisposed)
				return;
			if(card == null)
			{
				ClearCardImage();
				return;
			}
			var (requestId, cancellationToken) = BeginImageRequest();
			var imageCard = CreateBattlegroundsImageCard(card, isPremium);
			_imageRequestCard = imageCard;

			var fullImage = AssetDownloaders.cardImageDownloader?.TryGetAssetData(imageCard);
			if(fullImage != null)
			{
				var cacheKey = GetPreparedImageCacheKey(imageCard, fullCard: true);
				if(TryGetPreparedImage(cacheKey, fullImage, out var preparedFullImage))
					CardImage = preparedFullImage;
				else
				{
					CardImage = null;
					_ = ObserveAsync(PrepareFullCardImageAsync(imageCard, fullImage, requestId));
				}
				return;
			}

			var portrait = AssetDownloaders.cardPortraitDownloader?.TryGetAssetData(imageCard);
			if(portrait != null)
			{
				var cacheKey = GetPreparedImageCacheKey(imageCard, fullCard: false);
				if(TryGetPreparedImage(cacheKey, portrait, out var preparedPortrait))
				{
					CardImage = preparedPortrait;
					_ = ObserveAsync(LoadFullCardImageAsync(imageCard, requestId, cancellationToken));
				}
				else
				{
					CardImage = null;
					_ = ObserveAsync(PreparePortraitThenLoadFullCardImageAsync(imageCard, portrait, requestId, cancellationToken));
				}
				return;
			}

			var placeholderAsset = AssetDownloaders.cardPortraitDownloader?.PlaceholderAsset;
			if(TryGetPreparedImage(PlaceholderCacheKey, placeholderAsset, out var placeholder))
			{
				CardImage = placeholder;
				_ = ObserveAsync(LoadPortraitThenFullCardImageAsync(imageCard, requestId, cancellationToken));
			}
			else
			{
				CardImage = null;
				_ = ObserveAsync(PreparePlaceholderThenLoadCardImageAsync(imageCard, placeholderAsset, requestId, cancellationToken));
			}
		}

		public void ReloadCardAssets()
		{
			if(IsDisposed)
				return;
			if(_hasCurrentStats)
				CardName = FormatCardName(_currentCard, _currentCardId);
			if(ShowCardImage && _currentCard != null)
				SetCardImage(_currentCard, _currentCardIsPremium);
		}

		public static void InvalidatePreparedImageCache()
		{
			lock(PreparedImageCacheSync)
			{
				PreparedImageCache.Clear();
				PreparedImageCacheOrder.Clear();
			}
		}

		private static Hearthstone_Deck_Tracker.Hearthstone.Card CreateBattlegroundsImageCard(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			bool isPremium)
		{
			return new Hearthstone_Deck_Tracker.Hearthstone.Card(card.Id)
			{
				BaconCard = true,
				BaconTriple = isPremium,
			};
		}

		private async Task PreparePortraitThenLoadFullCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			ImageSource portrait,
			int requestId,
			CancellationToken cancellationToken)
		{
			var preparedPortrait = await PrepareImageAsync(
				portrait,
				GetPreparedImageCacheKey(card, fullCard: false),
				fullCard: false);
			if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
				return;
			if(preparedPortrait != null)
				await SetImageOnUiAsync(preparedPortrait, requestId);
			await LoadFullCardImageAsync(card, requestId, cancellationToken);
		}

		private async Task PrepareFullCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			ImageSource fullImage,
			int requestId)
		{
			var preparedFullImage = await PrepareImageAsync(
				fullImage,
				GetPreparedImageCacheKey(card, fullCard: true),
				fullCard: true);
			if(preparedFullImage != null && !IsDisposed && requestId == _imageRequestId)
				await SetImageOnUiAsync(preparedFullImage, requestId);
		}

		private async Task PreparePlaceholderThenLoadCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			ImageSource? placeholderAsset,
			int requestId,
			CancellationToken cancellationToken)
		{
			var placeholder = await PrepareImageAsync(
				placeholderAsset,
				PlaceholderCacheKey,
				fullCard: false);
			if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
				return;
			if(placeholder != null)
				await SetImageOnUiAsync(placeholder, requestId);
			await LoadPortraitThenFullCardImageAsync(card, requestId, cancellationToken);
		}

		private async Task LoadPortraitThenFullCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			int requestId,
			CancellationToken cancellationToken)
		{
			if(IsDisposed || cancellationToken.IsCancellationRequested)
				return;
			var portrait = AssetDownloaders.cardPortraitDownloader == null
				? null
				: await AssetDownloaders.cardPortraitDownloader.GetAssetData(card);
			if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
				return;
			if(portrait == null)
			{
				await LoadFullCardImageAsync(card, requestId, cancellationToken);
				return;
			}
			var preparedPortrait = await PrepareImageAsync(
				portrait,
				GetPreparedImageCacheKey(card, fullCard: false),
				fullCard: false);
			if(preparedPortrait != null && !IsDisposed && requestId == _imageRequestId && !cancellationToken.IsCancellationRequested)
				await SetImageOnUiAsync(preparedPortrait, requestId);
			await LoadFullCardImageAsync(card, requestId, cancellationToken);
		}

		private async Task LoadFullCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			int requestId,
			CancellationToken cancellationToken)
		{
			if(AssetDownloaders.cardImageDownloader == null)
				return;
			for(var attempt = 0; attempt < FullImageDownloadAttempts; attempt++)
			{
				if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
					return;
				if(attempt > 0 && !await DelayAsync(FullImageRetryDelay, cancellationToken))
					return;
				if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
					return;

				var fullImage = AssetDownloaders.cardImageDownloader?.TryGetAssetData(card);
				if(fullImage == null && AssetDownloaders.cardImageDownloader != null)
					fullImage = await AssetDownloaders.cardImageDownloader.GetAssetData(card);
				if(fullImage == null)
					continue;
				await PrepareAndSetFullCardImageAsync(card, fullImage, requestId);
				return;
			}

			// Card Types uses the same HDT cache. Poll a bounded number of times without network requests.
			for(var poll = 0; poll < FullImageCachePollAttempts; poll++)
			{
				if(IsDisposed || requestId != _imageRequestId || !await DelayAsync(FullImageRetryDelay, cancellationToken))
					return;
				if(IsDisposed || requestId != _imageRequestId || cancellationToken.IsCancellationRequested)
					return;
				var cachedImage = AssetDownloaders.cardImageDownloader?.TryGetAssetData(card, validate: false);
				if(cachedImage == null)
					continue;
				await PrepareAndSetFullCardImageAsync(card, cachedImage, requestId);
				return;
			}

			if(!IsDisposed && requestId == _imageRequestId)
				_imageRequestCard = null;
		}

		private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
		{
			if(cancellationToken.IsCancellationRequested)
				return false;
			try
			{
				await Task.Delay(delay, cancellationToken);
				return !cancellationToken.IsCancellationRequested;
			}
			catch(OperationCanceledException)
			{
				return false;
			}
			catch(ObjectDisposedException)
			{
				return false;
			}
		}

		private async Task PrepareAndSetFullCardImageAsync(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			ImageSource fullImage,
			int requestId)
		{
			var preparedFullImage = await PrepareImageAsync(
				fullImage,
				GetPreparedImageCacheKey(card, fullCard: true),
				fullCard: true);
			if(preparedFullImage != null && !IsDisposed && requestId == _imageRequestId)
				await SetImageOnUiAsync(preparedFullImage, requestId);
		}

		private static Task<ImageSource?> PrepareImageAsync(ImageSource? image, string? cacheKey, bool fullCard)
		{
			if(TryGetPreparedImage(cacheKey, image, out var cached))
				return Task.FromResult<ImageSource?>(cached);

			var frozenImage = FreezeIfPossible(image);
			if(frozenImage is BitmapSource bitmap && bitmap.IsFrozen)
			{
				return Task.Run(() =>
				{
					var prepared = fullCard
						? PrepareFullCardImage(bitmap)
						: PreparePortraitImage(bitmap);
					AddPreparedImage(cacheKey, bitmap, prepared);
					return prepared;
				});
			}

			var fallback = fullCard
				? PrepareFullCardImage(frozenImage)
				: PreparePortraitImage(frozenImage);
			AddPreparedImage(cacheKey, frozenImage, fallback);
			return Task.FromResult(fallback);
		}

		private static string? GetPreparedImageCacheKey(
			Hearthstone_Deck_Tracker.Hearthstone.Card card,
			bool fullCard)
		{
			return string.IsNullOrWhiteSpace(card.Id)
				? null
				: card.Id + (card.BaconTriple ? ":triple" : ":normal") + (fullCard ? ":full" : ":portrait");
		}

		private static bool TryGetPreparedImage(string? cacheKey, ImageSource? source, out ImageSource image)
		{
			if(cacheKey != null && source != null)
			{
				lock(PreparedImageCacheSync)
				{
					if(PreparedImageCache.TryGetValue(cacheKey, out var cached)
					   && ReferenceEquals(cached.Source, source))
					{
						image = cached.Prepared;
						return true;
					}
				}
			}
			image = null!;
			return false;
		}

		private static void AddPreparedImage(string? cacheKey, ImageSource? source, ImageSource? prepared)
		{
			if(cacheKey == null || source == null || prepared == null)
				return;
			lock(PreparedImageCacheSync)
			{
				if(PreparedImageCache.TryGetValue(cacheKey, out var cached))
				{
					if(ReferenceEquals(cached.Source, source))
						return;
					PreparedImageCache[cacheKey] = new PreparedImageCacheEntry(source, prepared);
					return;
				}
				while(PreparedImageCache.Count >= MaximumPreparedImageCacheEntries
				      && PreparedImageCacheOrder.Count > 0)
					PreparedImageCache.Remove(PreparedImageCacheOrder.Dequeue());
				PreparedImageCache[cacheKey] = new PreparedImageCacheEntry(source, prepared);
				PreparedImageCacheOrder.Enqueue(cacheKey);
			}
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
			CancelPendingImageLoad();
			_currentCard = null;
			_currentCardId = null;
			_currentCardIsPremium = false;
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
