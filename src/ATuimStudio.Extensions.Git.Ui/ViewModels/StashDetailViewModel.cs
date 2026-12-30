using ATuimStudio.Common;
using ATuimStudio.Extensions.Core;
using ATuimStudio.Extensions.TextDiffView;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATuimStudio.Extensions.Git
{
	sealed partial class StashDetailViewModel : ObservableObject, IDisposable
	{
		ITextDiffViewHandle? _textDiffViewHandle;

		readonly ISub<IGitStashForDetailRequest> _subGitStashForDetailRequest;
		readonly ITextDiffView _textDiffView;

		public StashDetailViewModel(ISub<IGitStashForDetailRequest> subGitStashForDetailRequest, ITextDiffView textDiffView)
		{
			_subGitStashForDetailRequest = subGitStashForDetailRequest;
			_textDiffView = textDiffView;

			subGitStashForDetailRequest.Register(HandleRequest);
		}

		[ObservableProperty]
		public partial DateTimeOffset? When { get; private set; }
		[ObservableProperty]
		public partial string? Message { get; private set; }

		[ObservableProperty]
		public partial IEnumerable<DiffNode>? DiffTree { get; private set; }

		void HandleRequest(IGitStashForDetailRequest request)
		{
			static IEnumerable<DiffNode> GetTree(IEnumerable<(ICommitDiffItem DiffItem, ICommit Commit)> items)
			{
				IReadOnlyCollection<TreeMaker.INode<(ICommitDiffItem DiffItem, ICommit Commit)>> tree = TreeMaker.Make(
					items.Select(static item => (item.DiffItem.Path.Split(GitViewModel._pathSeparators, StringSplitOptions.RemoveEmptyEntries), item))
					);

				static IEnumerable<DiffNode> ConvertNodes(IEnumerable<TreeMaker.INode<(ICommitDiffItem DiffItem, ICommit Commit)>> nodes, string parentPath)
					=> nodes.OrderBy(static x => x.Name).Select(x => { string fullpath = Path.Combine(parentPath, x.Name); return new DiffNode(fullpath, x.Name, ConvertNodes(x.Children, fullpath), x.HasData ? x.Data.DiffItem : default, x.HasData ? x.Data.Commit : default); });
				return ConvertNodes(tree, "");
			}

			IStash stash = request.Stash;
			List<(ICommitDiffItem DiffItem, ICommit Commit)> diff = [];
			void AddCommit(ICommit commit)
				=> diff.AddRange(stash.Repository.GetCommitFiles(commit.Sha).Select(x => (x, commit)));
			AddCommit(stash.Index);
			AddCommit(stash.WorkTree);
			AddCommit(stash.Untracked);
			IEnumerable<DiffNode> diffTree = GetTree(diff);
			When = stash.WorkTree.When;
			Message = stash.Message;
			DiffTree = diffTree;
		}

		[RelayCommand]
		void RowClick(DiffNode diffNode)
		{
			ICommitDiffItem? item = diffNode.CommitDiffItem;
			ICommit? commit = diffNode.Commit;
			if (item == null || commit == null)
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
			_subGitStashForDetailRequest.Unregister(HandleRequest);
		}

		public record DiffNode(string Path, string Name, IEnumerable<DiffNode> Children, ICommitDiffItem? CommitDiffItem, ICommit? Commit)
		{
			public bool IsExpanded { get; set; } = true;
		}
	}
}
