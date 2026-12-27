using AvalApp.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.TextMate;
using DiffPlex.DiffBuilder.Model;
using System.Collections.Frozen;
using TextMateSharp.Grammars;

namespace ATuimStudio.Extensions.TextDiffView.Views;

public partial class DocumentView : UserControl
{
	public static readonly StyledProperty<IDocument?> DocumentContentProperty =
		AvaloniaProperty.Register<DocumentView, IDocument?>(nameof(DocumentContent));
	public IDocument? DocumentContent
	{
		get => GetValue(DocumentContentProperty);
		set => SetValue(DocumentContentProperty, value);
	}

	public static readonly StyledProperty<bool> IsReadOnlyProperty =
		AvaloniaProperty.Register<DocumentView, bool>(nameof(IsReadOnly));
	public bool IsReadOnly
	{
		get => GetValue(IsReadOnlyProperty);
		set => SetValue(IsReadOnlyProperty, value);
	}
	public static readonly StyledProperty<FrozenDictionary<int, int>?> DiffModelProperty =
		AvaloniaProperty.Register<DocumentView, FrozenDictionary<int, int>?>(nameof(DiffModel));
	public FrozenDictionary<int, int>? DiffModel
	{
		get => GetValue(DiffModelProperty);
		set { SetValue(DiffModelProperty, value); _visualLineShifter.DiffModel = value; }
	}

	readonly VisualLineShifter _visualLineShifter;

	public DocumentView()
	{
		InitializeComponent();

		//Initial setup of TextMate.
		RegistryOptions registryOptions = new RegistryOptions(ThemeName.DarkPlus);
		TextMate.Installation textMateInstallation = Editor.InstallTextMate(registryOptions);
		textMateInstallation.SetGrammar(registryOptions.GetScopeByLanguageId("csharp"));

		Editor.TextArea.TextView.LineTransformers.Add(_visualLineShifter = new VisualLineShifter());
		Editor.TextArea.TextView.BackgroundRenderers.Add(new ShiftedLinesBandRenderer());
	}

	/// <summary>
	/// Applies diff highlighting to a single editor pane of a side-by-side diff.
	/// Line numbers are handled by the DiffLineNumberMargin in LeftMargins (skips blank/virtual lines).
	/// </summary>
	/// <param name="editor">The editor to highlight.</param>
	/// <param name="pane">The <see cref="DiffPaneModel"/> for this editor's side of the diff.</param>
	/// <param name="rowInsDel">Whole-row color for deleted/inserted lines.</param>
	/// <param name="spanInsDel">Inline span color for deleted/inserted text.</param>
	/// <param name="rowModified">Whole-row color for modified lines.</param>
	/// <param name="spanModified">Inline span color for modified text.</param>
	public void ApplyDiffHighlighting(DiffPaneModel pane, IBrush rowInsDel, IBrush spanInsDel, IBrush rowModified, IBrush spanModified)
	{
		TextEditor editor = Editor;

		var textView = editor.TextArea.TextView;
		if (textView is null)
			return;

		var lineSpans = BuildLineSpans(pane, rowInsDel, spanInsDel, rowModified, spanModified);

		// Total width of left margins (line numbers, folding, etc.) so that
		// X positions from GetVisualPosition (relative to content area) map
		// correctly to the TextView's drawing context (relative to control edge).
		double marginWidth = 0;
		/*foreach (var margin in editor.TextArea.LeftMargins)
			marginWidth += margin.Bounds.Width;*/

		// Remove any previously added diff renderer.
		var existing = textView.BackgroundRenderers.OfType<DiffBackgroundRenderer>().FirstOrDefault();
		if (existing is not null)
			textView.BackgroundRenderers.Remove(existing);

		textView.BackgroundRenderers.Add(new DiffBackgroundRenderer(lineSpans, marginWidth));
	}

	static Dictionary<int, List<DiffSpan>> BuildLineSpans(DiffPaneModel pane, IBrush rowInsDel, IBrush spanInsDel, IBrush rowModified, IBrush spanModified)
	{
		var result = new Dictionary<int, List<DiffSpan>>();

		int lineNumber;

		foreach (var piece in pane.Lines)
		{
			if (!piece.Position.HasValue)
				continue;
			lineNumber = piece.Position.Value;

			var spans = new List<DiffSpan>();
			int lineLength = piece.Text?.Length ?? 0;

			if (piece.Type == ChangeType.Modified && piece.SubPieces.Count > 0)
			{
				// Highlight the whole modified row (darker, full width).
				if (lineLength > 0)
					spans.Add(new DiffSpan(0, lineLength, rowModified, IsFullLine: true));

				// Inline span changes within the modified line (lighter, drawn on top).
				// sub.Position is not reliable; compute span start by summing lengths of previous sub-pieces.
				int charOffset = 0;
				foreach (var sub in piece.SubPieces)
				{
					int length = sub.Text?.Length ?? 0;

					if (sub.Type != ChangeType.Unchanged && length > 0)
					{
						IBrush brush = sub.Type switch
						{
							ChangeType.Deleted => spanInsDel,
							ChangeType.Inserted => spanInsDel,
							_ => spanModified
						};

						spans.Add(new DiffSpan(charOffset, length, brush, IsFullLine: false));
					}

					charOffset += length;
				}
			}
			else if (piece.Type is ChangeType.Deleted or ChangeType.Inserted)
			{
				// Whole line inserted or deleted (darker, full width).
				spans.Add(new DiffSpan(0, lineLength, rowInsDel, IsFullLine: true));
			}

			if (spans.Count > 0)
				result[lineNumber] = spans;
		}

		return result;
	}

	record DiffSpan(int Start, int Length, IBrush Brush, bool IsFullLine)
	{
		public int End => Start + Length;
	}

	private sealed class DiffBackgroundRenderer : IBackgroundRenderer
	{
		private readonly IReadOnlyDictionary<int, List<DiffSpan>> _lineSpans;
		private readonly double _marginWidth;

		public DiffBackgroundRenderer(IReadOnlyDictionary<int, List<DiffSpan>> lineSpans, double marginWidth)
		{
			_lineSpans = lineSpans;
			_marginWidth = marginWidth;
		}

		public KnownLayer Layer => KnownLayer.Background;

		public void Draw(TextView textView, DrawingContext drawingContext)
		{
			foreach (var visualLine in textView.VisualLines)
			{
				int lineNumber = visualLine.FirstDocumentLine.LineNumber;

				if (!_lineSpans.TryGetValue(lineNumber, out var spans))
					continue;

				foreach (var span in spans)
				{
					double rectX, rectWidth;

					if (span.IsFullLine)
					{
						// Full-width highlight: span the entire content area width.
						rectX = _marginWidth;
						rectWidth = textView.Bounds.Width - _marginWidth;
					}
					else
					{
						// Inline span highlight: cover only the changed text range.
						// Subtract HorizontalOffset so highlights move correctly when scrolling horizontally.
						var posStart = textView.GetVisualPosition(new TextViewPosition(lineNumber, span.Start + 1), (VisualYPosition)0);
						var posEnd = textView.GetVisualPosition(new TextViewPosition(lineNumber, span.End + 1), (VisualYPosition)0);
						rectX = _marginWidth + posStart.X - textView.HorizontalOffset;
						rectWidth = posEnd.X - posStart.X;
					}

					var rect = new Rect(
						rectX,
						visualLine.VisualTop - textView.VerticalOffset,
						rectWidth,
						visualLine.Height
					);
					drawingContext.FillRectangle(span.Brush, rect);
				}
			}
		}
	}
}
