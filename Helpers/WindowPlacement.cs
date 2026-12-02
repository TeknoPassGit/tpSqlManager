using System;
using System.Drawing;
using System.Linq;
namespace TpSqlManager.Helpers
{
    public static class WindowPlacement
    {
        public static Rectangle Fit(Rectangle requested, Rectangle[] workingAreas, Size minimum)
        {
            if (workingAreas == null || workingAreas.Length == 0) workingAreas = new[] { new Rectangle(0, 0, 1366, 728) };
            var screen = workingAreas.OrderByDescending(area => { var intersection = Rectangle.Intersect(requested, area); return (long)Math.Max(0, intersection.Width) * Math.Max(0, intersection.Height); }).First();
            int width = Math.Min(screen.Width, Math.Max(minimum.Width, requested.Width)), height = Math.Min(screen.Height, Math.Max(minimum.Height, requested.Height));
            return new Rectangle(Math.Max(screen.Left, Math.Min(requested.X, screen.Right - width)), Math.Max(screen.Top, Math.Min(requested.Y, screen.Bottom - height)), width, height);
        }
        public static int Splitter(int requested, int available, int firstMinimum, int secondMinimum, int splitter)
        { return Math.Max(firstMinimum, Math.Min(requested, Math.Max(firstMinimum, available - secondMinimum - splitter))); }
    }
}
