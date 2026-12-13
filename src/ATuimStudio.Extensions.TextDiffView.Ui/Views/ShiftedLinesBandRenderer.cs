using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace AvalApp.Views
{
	public sealed class ShiftedLinesBandRenderer : IBackgroundRenderer
	{
		readonly static IBrush _brush = new SolidColorBrush(Color.FromArgb(31, 255, 255, 255));
		readonly static IPen _pen = new Pen(new SolidColorBrush(Color.FromArgb(64, 255, 255, 255)));

		public KnownLayer Layer => KnownLayer.Background;

		public void Draw(TextView textView, DrawingContext drawingContext)
		{
			foreach (VisualLine visualLine in textView.VisualLines)
				if (visualLine.LineShiftY != 0)
				{
					double top = textView.GetVisualTopByDocumentLine(visualLine.FirstDocumentLine.LineNumber);
					Rect rect = new Rect(0, top + visualLine.AbsoluteShiftY - visualLine.LineShiftY - textView.ScrollOffset.Y, textView.Bounds.Width, visualLine.LineShiftY);
					drawingContext.DrawRectangle(_brush, null, rect);

					drawingContext.DrawLine(_pen, rect.BottomLeft, rect.TopRight);
					drawingContext.DrawLine(_pen, rect.TopLeft, rect.BottomRight);
				}
		}
	}
}
