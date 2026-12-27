using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using System.Collections.Frozen;

namespace ATuimStudio.Extensions.TextDiffView.Views;

public partial class TextDiffViewView : UserControl, ITextDiffViewHandle
{
	private static readonly IBrush RowDeleted = new SolidColorBrush(Color.FromRgb(0x2D, 0, 0));
	private static readonly IBrush SpanDeleted = new SolidColorBrush(Color.FromRgb(0x52, 0x1D, 0x1D));
	private static readonly IBrush RowInserted = new SolidColorBrush(Color.FromRgb(0x15, 0x35, 0x2C));
	private static readonly IBrush SpanInserted = new SolidColorBrush(Color.FromRgb(0x26, 0x5E, 0x4D));

	public TextDiffViewView()
	{
		InitializeComponent();
	}

	public TextDiffViewView(TextInfo left, TextInfo right) : this()
	{
		static void SyncScroll(TextEditor source, TextEditor target)
		{
			target.ScrollToVerticalOffset(source.TextArea.TextView.ScrollOffset.Y);
			target.ScrollToHorizontalOffset(source.TextArea.TextView.ScrollOffset.X);
		}
		LeftDocument.Editor.TextArea.TextView.ScrollOffsetChanged += (s, e) => SyncScroll(LeftDocument.Editor, RightDocument.Editor);
		RightDocument.Editor.TextArea.TextView.ScrollOffsetChanged += (s, e) => SyncScroll(RightDocument.Editor, LeftDocument.Editor);

		Change(left, right);
	}

	public void Change(TextInfo left, TextInfo right)
	{
		string textLeft = left.Text;
		string textRight = right.Text;

		// Compute the text diff and visualize it in both editors via extensions.
		SideBySideDiffModel diff = SideBySideDiffBuilder.Diff(textLeft, textRight);

		LeftDocument.DiffModel = PrepareShifts(diff.OldText);
		RightDocument.DiffModel = PrepareShifts(diff.NewText);

		// DiffView provides different content to each TextEditor.
		LeftDocument.DocumentContent = new TextDocument(new StringTextSource(textLeft)) { FileName = "/left.txt" };
		RightDocument.DocumentContent = new TextDocument(new StringTextSource(textRight)) { FileName = "/right.txt" };

		LeftDocument.ApplyDiffHighlighting(diff.OldText, RowDeleted, SpanDeleted, RowDeleted, SpanDeleted);
		RightDocument.ApplyDiffHighlighting(diff.NewText, RowInserted, SpanInserted, RowInserted, SpanInserted);
	}

	static FrozenDictionary<int, int> PrepareShifts(DiffPaneModel diffModel)
	{
		Dictionary<int, int> result = new Dictionary<int, int>();
		if (diffModel.HasDifferences)
		{
			int shiftY = 0;
			foreach (DiffPiece diffLine in diffModel.Lines)
			{
				if (diffLine.Type == ChangeType.Imaginary)
					shiftY++;
				else
				{
					if (shiftY != 0)
						result[diffLine.Position!.Value] = shiftY;
					shiftY = 0;
				}
			}
		}
		return result.ToFrozenDictionary();
	}
}
