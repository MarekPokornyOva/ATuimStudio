using ATuimStudio.Common;
using ATuimStudio.Extensions.Core;
using ATuimStudio.Extensions.TextDiffView;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATuimStudio.Extensions.Git
{
	sealed partial class CommitDetailViewModel : ObservableObject, IDisposable
	{
		ITextDiffViewHandle? _textDiffViewHandle;

		readonly ISub<IGitCommitForDetailRequest> _subGitCommitForDetailRequest;
		readonly ITextDiffView _textDiffView;

		public CommitDetailViewModel(ISub<IGitCommitForDetailRequest> subGitCommitForDetailRequest, ITextDiffView textDiffView)
		{
			_subGitCommitForDetailRequest = subGitCommitForDetailRequest;
			_textDiffView = textDiffView;

			subGitCommitForDetailRequest.Register(HandleRequest);
		}

		[ObservableProperty]
		public partial ICommit? Commit { get; private set; }

		[ObservableProperty]
		public partial IEnumerable<DiffNode>? DiffTree { get; private set; }

		void HandleRequest(IGitCommitForDetailRequest request)
		{
			static IEnumerable<DiffNode> GetTree(IEnumerable<ICommitDiffItem> items)
			{
				IReadOnlyCollection<TreeMaker.INode<ICommitDiffItem>> tree = TreeMaker.Make(
					items.Select(static item => (item.Path.Split(GitViewModel._pathSeparators, StringSplitOptions.RemoveEmptyEntries), item))
					);

				static IEnumerable<DiffNode> ConvertNodes(IEnumerable<TreeMaker.INode<ICommitDiffItem>> nodes, string parentPath)
					=> nodes.OrderBy(static x => x.Name).Select(x => { string fullpath = Path.Combine(parentPath, x.Name); return new DiffNode(fullpath, x.Name, ConvertNodes(x.Children, fullpath), x.HasData ? x.Data : default); });
				return ConvertNodes(tree, "");
			}

			ICommit commit = request.Commit;
			IReadOnlyList<ICommitDiffItem> diff = commit.Repository.GetCommitFiles(commit.Sha);
			IEnumerable<DiffNode> diffTree = GetTree(diff);
			Commit = commit;
			DiffTree = diffTree;
		}

		[RelayCommand]
		void RowClick(DiffNode diffNode)
		{
			ICommit? commit = Commit;
			if (commit == null)
				return;
			ICommitDiffItem? item = diffNode.CommitDiffItem;
			if (item == null)
				return;

			string? left = commit.Parents.Count == 0 ? "" : commit.Repository.GetFileText(commit.Parents[0], item.OldPath);
			string? right = commit.Repository.GetFileText(commit, item.Path);
			if (left != null || right != null)
			{
				TextInfo tiLeft = new TextInfo(left ?? "");
				TextInfo tiRight = new TextInfo(right ?? "");

				if (_textDiffViewHandle == null)
					_textDiffViewHandle = _textDiffView.ShowDiff(commit.Sha, tiLeft, tiRight);
				else
					_textDiffViewHandle.Change(tiLeft, tiRight);
			}
		}

		public void Dispose()
		{
			_subGitCommitForDetailRequest.Unregister(HandleRequest);
		}

		public record DiffNode(string Path, string Name, IEnumerable<DiffNode> Children, ICommitDiffItem? CommitDiffItem)
		{
			public bool IsExpanded { get; set; } = true;
		}
	}
}
