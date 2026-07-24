using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker;

namespace ShowCardStats
{
	internal sealed class HdtBoardHitTestApi
	{
		private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		private static readonly object ApiSync = new object();
		private static Type? _boundOverlayType;
		private static HdtBoardHitTestApi? _boundApi;
		private static bool _bindingFailed;
		private static int _compatibilityWarningLogged;
		private static long _nextInvocationWarningTicks;

		public static bool IsBindingUnsupported { get; private set; }

		private HdtBoardHitTestApi(Type overlayType)
		{
			CanvasInfo = RequireField(overlayType, "CanvasInfo");
			PlayerBoard = RequireField(overlayType, "PlayerBoardItemsControl");
			OpponentBoard = RequireField(overlayType, "OppBoardItemsControl");
			GetBoardHoverTargets = overlayType.GetMethod(
				"GetBoardHoverTargets",
				Flags,
				binder: null,
				types: new[] { typeof(ItemsControl) },
				modifiers: null)
				?? throw new MissingMethodException(overlayType.FullName, "GetBoardHoverTargets(ItemsControl)");
			EllipseContains = overlayType.GetMethod(
				"EllipseContains",
				Flags,
				binder: null,
				types: new[] { typeof(Ellipse), typeof(Point) },
				modifiers: null)
				?? throw new MissingMethodException(overlayType.FullName, "EllipseContains(Ellipse, Point)");

			if(!typeof(FrameworkElement).IsAssignableFrom(CanvasInfo.FieldType))
				throw new InvalidOperationException("Unexpected CanvasInfo type: " + CanvasInfo.FieldType);
			if(!typeof(ItemsControl).IsAssignableFrom(PlayerBoard.FieldType)
			   || !typeof(ItemsControl).IsAssignableFrom(OpponentBoard.FieldType))
				throw new InvalidOperationException("Unexpected board ItemsControl field type.");
			if(EllipseContains.ReturnType != typeof(bool))
				throw new InvalidOperationException("Unexpected EllipseContains return type.");
		}

		private FieldInfo CanvasInfo { get; }
		private FieldInfo PlayerBoard { get; }
		private FieldInfo OpponentBoard { get; }
		private MethodInfo GetBoardHoverTargets { get; }
		private MethodInfo EllipseContains { get; }

		public FrameworkElement? GetCanvas(object overlay) => CanvasInfo.GetValue(overlay) as FrameworkElement;

		public ItemsControl? GetBoard(object overlay, BoardSide side)
		{
			var field = side == BoardSide.Player ? PlayerBoard : OpponentBoard;
			return field.GetValue(overlay) as ItemsControl;
		}

		public IEnumerable<Ellipse>? GetTargets(object overlay, ItemsControl itemsControl)
		{
			return GetBoardHoverTargets.Invoke(overlay, new object[] { itemsControl }) as IEnumerable<Ellipse>;
		}

		public bool Contains(object overlay, Ellipse ellipse, Point cursor)
		{
			return EllipseContains.Invoke(overlay, new object[] { ellipse, cursor }) is true;
		}

		public static HdtBoardHitTestApi? TryGet(object overlay)
		{
			var overlayType = overlay.GetType();
			lock(ApiSync)
			{
				if(_boundOverlayType == overlayType)
					return _bindingFailed ? null : _boundApi;

				_boundOverlayType = overlayType;
				_boundApi = null;
				_bindingFailed = false;
				try
				{
					_boundApi = new HdtBoardHitTestApi(overlayType);
					return _boundApi;
				}
				catch(Exception ex)
				{
					_bindingFailed = true;
					LogBindingFailure(ex);
					return null;
				}
			}
		}

		private static FieldInfo RequireField(Type type, string name)
		{
			return type.GetField(name, Flags) ?? throw new MissingFieldException(type.FullName, name);
		}

		private static void LogBindingFailure(Exception ex)
		{
			IsBindingUnsupported = true;
			if(Interlocked.Exchange(ref _compatibilityWarningLogged, 1) != 0)
				return;
			var hdtVersion = typeof(Core).Assembly.GetName().Version?.ToString() ?? "unknown";
			Diagnostics.Warn("Unsupported HDT overlay API. HDT=" + hdtVersion + ". " + ex);
		}

		public static void LogInvocationFailure(Exception ex)
		{
			var nowTicks = DateTime.UtcNow.Ticks;
			var nextTicks = Interlocked.Read(ref _nextInvocationWarningTicks);
			if(nowTicks < nextTicks)
				return;
			var newNextTicks = DateTime.UtcNow.AddMinutes(10).Ticks;
			if(Interlocked.CompareExchange(ref _nextInvocationWarningTicks, newNextTicks, nextTicks) != nextTicks)
				return;
			Diagnostics.Warn("HDT overlay invocation failed: " + ex);
		}
	}
}
