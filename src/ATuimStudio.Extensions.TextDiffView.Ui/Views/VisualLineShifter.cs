using AvaloniaEdit.Rendering;
using System.Collections.Frozen;

namespace AvalApp.Views
{
	class VisualLineShifter : IVisualLineTransformer
	{
		public FrozenDictionary<int, int>? DiffModel { get; set; }

		public void Transform(ITextRunConstructionContext context, IList<VisualLineElement> elements)
		{
			int lineNumber = context.VisualLine.FirstDocumentLine.LineNumber;
			if (DiffModel == null || !DiffModel.TryGetValue(lineNumber, out int multiply))
				multiply = 0;
			context.VisualLine.LineShiftY = context.TextView.DefaultLineHeight * multiply;
		}
	}
}
