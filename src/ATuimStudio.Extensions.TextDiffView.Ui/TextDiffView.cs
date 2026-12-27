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

		public ITextDiffViewHandle ShowDiff(string windowTitle, TextInfo left, TextInfo right)
		{
			object vm = new object();

			TextDiffViewHandle handle = new TextDiffViewHandle();
			string paneId = $"{Extension.IdTextDiffView}-{handle.GetHashCode()}";
			object vmFactory(IServiceProvider _) => vm;
			_documentService.AddSpecialDocument(paneId, windowTitle,
				vmFactory,
				_ =>
				{
					TextDiffViewView v = new TextDiffViewView(left, right);
					handle.SetTarget(v,
						() => _documentService.AddSpecialDocument(paneId, windowTitle,
							vmFactory,
							_ => v
							)
					);
					return v;
				}
			);
			return handle;
		}

		class TextDiffViewHandle : ITextDiffViewHandle
		{
			ITextDiffViewHandle? _target;
			Action? _opener;

			public void SetTarget(ITextDiffViewHandle value, Action opener)
			{
				_target = value;
				_opener = opener;
			}

			public void Change(TextInfo left, TextInfo right)
			{
				if (_target != null && _opener != null)
				{
					_opener();
					_target.Change(left, right);
				}
			}
		}
	}
}
