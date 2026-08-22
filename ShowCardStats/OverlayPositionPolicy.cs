using System;
using System.Collections.Generic;
using System.Windows;

namespace ShowCardStats
{
	public static class OverlayPositionPolicy
	{
		public static Point EnsureVisible(Rect window, IReadOnlyList<Rect> workAreas, double minimumVisibleArea)
		{
			if(workAreas == null)
				throw new ArgumentNullException(nameof(workAreas));
			if(workAreas.Count == 0 || minimumVisibleArea <= 0)
				return window.TopLeft;

			for(var index = 0; index < workAreas.Count; index++)
			{
				if(HasMinimumVisibleArea(window, workAreas[index], minimumVisibleArea))
					return window.TopLeft;
			}

			var target = FindClosestWorkArea(window, workAreas);
			var left = ClampToArea(window.Left, window.Width, target.Left, target.Right);
			var top = ClampToArea(window.Top, window.Height, target.Top, target.Bottom);
			return new Point(left, top);
		}

		public static bool HasMinimumVisibleArea(Rect window, Rect workArea, double minimumVisibleArea)
		{
			if(window.IsEmpty || workArea.IsEmpty || minimumVisibleArea <= 0)
				return false;
			var visibleWidth = Math.Max(0, Math.Min(window.Right, workArea.Right) - Math.Max(window.Left, workArea.Left));
			var visibleHeight = Math.Max(0, Math.Min(window.Bottom, workArea.Bottom) - Math.Max(window.Top, workArea.Top));
			return visibleWidth >= Math.Min(minimumVisibleArea, window.Width)
			       && visibleHeight >= Math.Min(minimumVisibleArea, window.Height);
		}

		private static Rect FindClosestWorkArea(Rect window, IReadOnlyList<Rect> workAreas)
		{
			var center = new Point(window.Left + window.Width / 2, window.Top + window.Height / 2);
			var closest = workAreas[0];
			var closestDistance = DistanceSquared(center, closest);
			for(var index = 1; index < workAreas.Count; index++)
			{
				var candidate = workAreas[index];
				var distance = DistanceSquared(center, candidate);
				if(distance >= closestDistance)
					continue;
				closest = candidate;
				closestDistance = distance;
			}
			return closest;
		}

		private static double DistanceSquared(Point point, Rect area)
		{
			var nearestX = Math.Max(area.Left, Math.Min(point.X, area.Right));
			var nearestY = Math.Max(area.Top, Math.Min(point.Y, area.Bottom));
			var deltaX = point.X - nearestX;
			var deltaY = point.Y - nearestY;
			return deltaX * deltaX + deltaY * deltaY;
		}

		private static double ClampToArea(double position, double size, double minimum, double maximum)
		{
			var maximumPosition = maximum - size;
			return maximumPosition < minimum
				? minimum
				: Math.Max(minimum, Math.Min(position, maximumPosition));
		}
	}
}
