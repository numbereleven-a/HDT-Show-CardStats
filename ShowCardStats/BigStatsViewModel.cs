using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.Utility.Assets;

namespace ShowCardStats
{
	public sealed class BigStatsViewModel : INotifyPropertyChanged
	{
		private ImageSource? _cardImage;
		private string _cardName = "Unknown";
		private string _attack = "Unknown";
		private string _health = "Unknown";
		private double _fontSize = 30;
		private double _scale = 1.0;
		private double _backgroundOpacity = 0.9;
		private int _imageRequestId;
		private bool _showCardImage = true;
		private Hearthstone_Deck_Tracker.Hearthstone.Card? _currentCard;

		public event PropertyChangedEventHandler? PropertyChanged;

		public ImageSource? CardImage
		{
			get => _cardImage;
			private set => SetField(ref _cardImage, value);
		}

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
				}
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

		public void Update(ResolvedStats stats, bool useThousandsSeparators, bool showCardImage)
		{
			CardName = stats.Card?.LocalizedName ?? stats.Card?.Name ?? stats.CardId ?? "Unknown";
			_currentCard = stats.Card;
			ShowCardImage = showCardImage;
			if(ShowCardImage)
				SetCardImage(stats.Card);
			else
				ClearCardImage();
			Attack = StatsFormatter.Format(stats.Attack, useThousandsSeparators);
			Health = StatsFormatter.Format(stats.Health, useThousandsSeparators);
		}

		private void ClearCardImage()
		{
			Interlocked.Increment(ref _imageRequestId);
			CardImage = null;
		}

		private void SetCardImage(Hearthstone_Deck_Tracker.Hearthstone.Card? card)
		{
			var requestId = Interlocked.Increment(ref _imageRequestId);
			if(card == null)
			{
				CardImage = null;
				return;
			}

			var portrait = AssetDownloaders.cardPortraitDownloader?.TryGetAssetData(card);
			if(portrait != null)
			{
				CardImage = FreezeIfPossible(portrait);
				_ = LoadFullCardImageAsync(card, requestId);
				return;
			}

			var fullImage = AssetDownloaders.cardImageDownloader?.TryGetAssetData(card);
			if(fullImage != null)
			{
				CardImage = FreezeIfPossible(fullImage);
				return;
			}

			CardImage = FreezeIfPossible(AssetDownloaders.cardPortraitDownloader?.PlaceholderAsset);
			_ = LoadPortraitThenFullCardImageAsync(card, requestId);
		}

		private async Task LoadPortraitThenFullCardImageAsync(Hearthstone_Deck_Tracker.Hearthstone.Card card, int requestId)
		{
			var portrait = AssetDownloaders.cardPortraitDownloader == null
				? null
				: await AssetDownloaders.cardPortraitDownloader.GetAssetData(card);
			if(requestId != _imageRequestId)
				return;
			if(portrait == null)
			{
				await LoadFullCardImageAsync(card, requestId);
				return;
			}
			var frozenPortrait = FreezeIfPossible(portrait);

			Application.Current.Dispatcher.Invoke(() =>
			{
				if(requestId == _imageRequestId)
					CardImage = frozenPortrait;
			});
			await LoadFullCardImageAsync(card, requestId);
		}

		private async Task LoadFullCardImageAsync(Hearthstone_Deck_Tracker.Hearthstone.Card card, int requestId)
		{
			var fullImage = AssetDownloaders.cardImageDownloader == null
				? null
				: await AssetDownloaders.cardImageDownloader.GetAssetData(card);
			if(fullImage == null || requestId != _imageRequestId)
				return;
			var frozenFullImage = FreezeIfPossible(fullImage);

			Application.Current.Dispatcher.Invoke(() =>
			{
				if(requestId == _imageRequestId)
					CardImage = frozenFullImage;
			});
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
