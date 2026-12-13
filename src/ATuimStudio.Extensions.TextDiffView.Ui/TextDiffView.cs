using ATuimStudio.Extensions.Core.Ui;
using ATuimStudio.Extensions.TextDiffView.Views;

namespace ATuimStudio.Extensions.TextDiffView
{
	sealed class TextDiffView : ITextDiffView
	{
		readonly IUiDocumentService _documentService;
		public TextDiffView(IUiDocumentService documentService)
		{
			_documentService = documentService;
		}

		public void ShowDiff(string windowTitle, TextInfo left, TextInfo right)
		{
			_documentService.AddSpecialDocument($"{Extension.IdTextDiffView}-{Guid.NewGuid():N}", windowTitle, static sp =>
				 new object(),
				_ => new TextDiffViewView(left, right)
			);
		}
	}
}
