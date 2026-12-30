using ATuimStudio.Common;
using ATuimStudio.Extensions.Core;
using ATuimStudio.Extensions.Core.Ui;
using ATuimStudio.Extensions.TextDiffView;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace ATuimStudio.Extensions.Git;

public sealed partial class GitViewModel : ViewModelBase<ViewModelBase.RepoNodeBase>
{
	public ObservableCollection<StatusNode> StatusUnstaged { get; } = [];
	public ObservableCollection<StatusNode> StatusStaged { get; } = [];

	[ObservableProperty]
	public partial string? CommitMessage { get; set; }

	[ObservableProperty]
	public partial bool Amend { get; set; }

	[ObservableProperty]
	public partial bool IsRemoteRepo { get; private set; }

	[ObservableProperty]
	public partial bool ChangesCollapsed { get; set; }
	[ObservableProperty]
	public partial bool StagedCollapsed { get; set; }
	[ObservableProperty]
	public partial bool StashesCollapsed { get; set; }

	public ObservableCollection<IStash> Stashes { get; } = [];

	readonly IDiskWatchService _diskWatchService;
	readonly IDialogService _dialogService;
	readonly ITextDiffView _textDiffView;
	readonly IUiDocumentService _uiDocumentService;
	readonly IUiWindowService _uiWindowService;
	readonly IPub<IGitStashForDetailRequest> _pubGitStashForDetailRequest;
	public GitViewModel(ISourceRepositoryFactory sourceRepositoryFactory, ISolutionService solutionService, IDiskWatchService diskWatchService, IUserOptionsManager userOptionsManager, IDialogService dialogService, ITextDiffView textDiffView, IUiDocumentService uiDocumentService, IUiWindowService uiWindowService, IPub<IGitStashForDetailRequest> pubGitStashForDetailRequest) : base(sourceRepositoryFactory, solutionService, userOptionsManager, true)
	{
		_diskWatchService = diskWatchService;
		_dialogService = dialogService;
		_textDiffView = textDiffView;
		_uiDocumentService = uiDocumentService;
		_uiWindowService = uiWindowService;
		_pubGitStashForDetailRequest = pubGitStashForDetailRequest;
		_diskWatchHandler = new DebouncingHandler(DiskContentChanged, 100).Handle;

		PostInitialize();
	}

	protected override void SelectedRepoChanged(ViewModelBase.RepoNodeBase? value)
	{
		RefreshStatus();
		Stashes.Clear();
		if (EnsureRepo(out ISourceRepository? repo))
		{
			IsRemoteRepo = repo.IsRemoteAvailable;
			Stashes.AddRange(repo.GetStashes());
		}
	}

	readonly Action<FileSystemEventArgs> _diskWatchHandler;
	protected override RepoNode CreateRepoNode(string path, string title, ISourceRepository repository)
		=> new RepoNode(path, title, repository, path == null ? null : _diskWatchService.Watch(path, _diskWatchHandler, null));

	static bool FilterFileStatus(IFileStatus fileStatus)
		=> !fileStatus.Status.HasFlag(FileStatus.Ignored);

	void DiskContentChanged(FileSystemEventArgs args)
	{
		ViewModelBase.RepoNodeBase? selectedRepo = SelectedRepo;
		if (selectedRepo == _allRepos || (selectedRepo != null && PathHelper.IsRootPathOf(selectedRepo.Path, args.FullPath)))
			Dispatcher.UIThread.Invoke(RefreshStatus);
	}

	#region build structures
	internal readonly static char[] _pathSeparators = ['/'];
	static (IEnumerable<StatusNode> unstaged, IEnumerable<StatusNode> staged) BuildStatusesStructure(IEnumerable<IFileStatus> statuses, ISourceRepository repository)
	{
		IFileStatus[] fileStatuses = [.. statuses.Where(FilterFileStatus)];

		static bool IsStaged(IFileStatus fileStatus)
		{
			FileStatus st = fileStatus.Status;
			return st == FileStatus.NewInIndex ||
					st == FileStatus.ModifiedInIndex ||
					st == FileStatus.DeletedFromIndex ||
					st == FileStatus.RenamedInIndex;
		}

		static IEnumerable<StatusNode> GetTree(IEnumerable<IFileStatus> fileStatuses, ISourceRepository repository)
		{
			IEnumerable<TreeMaker.INode<FileStatus>> tree = TreeMaker.Make(
				fileStatuses.Select(static item => (item.Path.Split(_pathSeparators, StringSplitOptions.RemoveEmptyEntries), item.Status))
				);

			static IEnumerable<StatusNode> ConvertNodes(IEnumerable<TreeMaker.INode<FileStatus>> nodes, string parentPath, ISourceRepository repository)
				=> nodes.OrderBy(static x => x.Name).Select(x => { string fullpath = Path.Combine(parentPath, x.Name); return new StatusNode(fullpath, x.Name, ConvertNodes(x.Children, fullpath, repository), repository, x.HasData ? x.Data : default); });
			return ConvertNodes(tree, "", repository);
		}
		return (GetTree(fileStatuses.Where(static x => !IsStaged(x)), repository), GetTree(fileStatuses.Where(IsStaged), repository));
	}
	#endregion build structures

	#region help classes
	public record StatusNode(string Path, string Name, IEnumerable<StatusNode> Children, ISourceRepository Repository, FileStatus? Status)
	{
		public bool IsExpanded { get; set; } = true;
	}
	public record RepoNode(string Path, string Title, ISourceRepository Repository, IWatchClient? WatchClient) : ViewModelBase.RepoNodeBase(Path, Title, Repository);
	#endregion help classes

	protected override void Dispose(bool disposing)
	{
		if (disposing)
			foreach (ViewModelBase.RepoNodeBase repoNode in Repos)
				((RepoNode)repoNode).WatchClient?.Dispose();

		base.Dispose(disposing);
	}

	void RefreshStatus()
	{
		ViewModelBase.RepoNodeBase? selectedRepo = SelectedRepo;
		ISourceRepository? repository = selectedRepo?.Repository;

		StatusUnstaged.Clear();
		StatusStaged.Clear();
		Stashes.Clear();

		if (selectedRepo == _allRepos)
			foreach (ViewModelBase.RepoNodeBase repo in Repos.Skip(1))
			{
				(IEnumerable<StatusNode> unstaged, IEnumerable<StatusNode> staged) = BuildStatusesStructure(repo.Repository.GetFilesStatus(), repo.Repository);
				StatusUnstaged.Add(new StatusNode("", repo.Path, unstaged, repo.Repository, null));
				StatusStaged.Add(new StatusNode("", repo.Path, staged, repo.Repository, null));
			}
		else
			if (repository != null)
			{
				(IEnumerable<StatusNode> unstaged, IEnumerable<StatusNode> staged) = BuildStatusesStructure(repository.GetFilesStatus(), repository);
				StatusUnstaged.AddRange(unstaged);
				StatusStaged.AddRange(staged);
				Stashes.AddRange(repository.GetStashes());
			}
	}

	[RelayCommand]
	void UndoChanges(StatusNode statusNode)
	{
		statusNode.Repository.Checkout(null, statusNode.Path);
		RefreshStatus();
	}

	[RelayCommand]
	void ChangesCollapse()
	{
		ChangesCollapsed = !ChangesCollapsed;
	}

	[RelayCommand]
	void StagedCollapse()
	{
		StagedCollapsed = !StagedCollapsed;
	}

	[RelayCommand]
	void StashesCollapse()
	{
		StashesCollapsed = !StashesCollapsed;
	}

	[RelayCommand]
	void Stage(StatusNode statusNode)
	{
		statusNode.Repository.Stage(statusNode.Path);
		RefreshStatus();
	}

	[RelayCommand]
	void Unstage(StatusNode statusNode)
	{
		statusNode.Repository.Unstage(statusNode.Path);
		RefreshStatus();
	}

	[RelayCommand]
	void UnstageAll()
	{
		if (SelectedRepo == null || SelectedRepo == _allRepos)
			return;
		SelectedRepo.Repository.Unstage("*");
		RefreshStatus();
	}

	[RelayCommand]
	void CommitAll()
		=> Commit(true);

	[RelayCommand]
	void CommitStaged()
		=> Commit(false);

	void Commit(bool stageAll)
	{
		if (!EnsureRepo(out ISourceRepository? repo))
			return;

		if (stageAll)
			repo.Stage("*");
		repo.Commit(CommitMessage ?? "", Amend);

		CommitMessage = "";
		RefreshStatus();
	}

	[RelayCommand]
	void StashAll()
	{
		if (!EnsureRepo(out ISourceRepository? repo))
			return;

		repo.Stash(CommitMessage ?? "");

		CommitMessage = "";
		RefreshStatus();
	}

	[RelayCommand]
	void StashViewChanges(IStash stash)
	{
		_uiWindowService.OpenPane(Extension.TypeStashDetail, WellKnownLayoutConstants.IdMainNavigation, string.Concat(Extension.IdStashDetail, stash.WorkTree.Sha), "Stash detail")
			?.ContinueWith(_ => _pubGitStashForDetailRequest.Raise(new GitStashForDetailRequest(stash)));
	}

	[RelayCommand]
	void StashApply(IStash stash)
	{
		if (EnsureRepo(out ISourceRepository? repo))
			repo.ApplyStash(stash);
	}

	[RelayCommand]
	void StashPop(IStash stash)
	{
		if (EnsureRepo(out ISourceRepository? repo))
			repo.PopStash(stash);
	}

	[RelayCommand]
	void StashDrop(IStash stash)
	{
		if (EnsureRepo(out ISourceRepository? repo))
			repo.DropStash(stash);
	}

	[RelayCommand]
	void Checkout()
	{
		if (!EnsureRepo(out ISourceRepository? repo))
			return;
		IBranch? b = SelectedBranch?.Branch;
		if (b == null)
			return;
		if (!repo.Checkout(b))
		{
			_dialogService.ShowMessage("Can't checkout the branch because of conflicts.");
			return;
		}
		RefreshStatus();
	}

	[RelayCommand]
	void Fetch()
	{
		if (EnsureRepo(out ISourceRepository? repo))
			repo.Fetch();
	}

	[RelayCommand]
	void Pull()
	{
		if (!EnsureRepo(out ISourceRepository? repo))
			return;
		IMergeResult res = repo.Pull();
		if (res.Status == MergeStatus.Conflicts)
			_dialogService.ShowMessage("Git pull resulted with conflict.");
	}

	[RelayCommand]
	void Push()
	{
		if (EnsureRepo(out ISourceRepository? repo))
			repo.Push();
	}

	bool EnsureRepo([NotNullWhen(true)] out ISourceRepository? sourceRepository)
	{
		var repoItem = SelectedRepo;
		if (repoItem == null || repoItem == _allRepos)
		{
			sourceRepository = default;
			return false;
		}
		sourceRepository = repoItem.Repository;
		return true;
	}

	[RelayCommand]
	void Staged_RowDoubleClick(StatusNode statusNode)
		=> ShowChange(statusNode);

	[RelayCommand]
	void Unstaged_RowDoubleClick(StatusNode statusNode)
		=> ShowChange(statusNode);

	protected override void SolutionService_OnSolutionUnloaded(object? sender, SolutionUnloadedEventArgs e)
	{
		base.SolutionService_OnSolutionUnloaded(sender, e);

		Stashes.Clear();
	}

	void ShowChange(StatusNode statusNode)
	{
		ISourceRepository repo = statusNode.Repository;
		string relativePath = statusNode.Path;
		string fullPath = Path.Combine(repo.Path, relativePath);
		FileStatus? itemFileStatus = statusNode.Status;
		if (!itemFileStatus.HasValue)
			return;
		FileStatus fileStatus = itemFileStatus.Value & (FileStatus.NewInWorkdir | FileStatus.ModifiedInWorkdir | FileStatus.DeletedFromWorkdir | FileStatus.NewInIndex | FileStatus.ModifiedInIndex | FileStatus.DeletedFromIndex);

		string GetWorktreeContent()
			=> _solutionService.GetDocumentContent(fullPath) ?? File.ReadAllText(fullPath);
		string? GetHeadContent()
			=> repo.GetFileText(repo.Head.Tip, relativePath);
		string? GetIndexContent()
		{
			Stream? headFileStream = repo.GetIndexFileContent(relativePath);
			if (headFileStream == null)
				return null;
			using (StreamReader reader = new StreamReader(headFileStream))
				return reader.ReadToEnd();
		}
		(string? Left, string? Right) GetDiff(Func<string?>? leftReader, Func<string?>? rightReader)
			=> (leftReader?.Invoke(), rightReader?.Invoke());

		(string? Left, string? Right) diff = default;
		if (fileStatus == FileStatus.NewInWorkdir)
		{
			// New, unstaged: absent from the index; present in the worktree.
			//diff = GetDiff(null, GetWorktreeContent);

			_uiDocumentService.SetActiveDocument(fullPath);
			return;
		}
		else if (fileStatus == (FileStatus.NewInIndex | FileStatus.ModifiedInWorkdir))
			// New, partially staged: index content compared with worktree content.
			diff = GetDiff(GetIndexContent, GetWorktreeContent);
		else if (fileStatus == FileStatus.NewInIndex)
		{
			// New, staged: absent from HEAD; present in the index.
			//diff = GetDiff(null, GetIndexContent);

			_uiDocumentService.SetActiveDocument(fullPath);
			return;
		}
		else if (fileStatus == FileStatus.ModifiedInWorkdir)
			// Tracked, modified only in the worktree.
			diff = GetDiff(GetIndexContent, GetWorktreeContent);
		else if (fileStatus == (FileStatus.ModifiedInIndex | FileStatus.ModifiedInWorkdir))
			// Tracked, with staged and unstaged edits: compare index with worktree.
			diff = GetDiff(GetIndexContent, GetWorktreeContent);
		else if (fileStatus == FileStatus.ModifiedInIndex)
			// Tracked, modified and staged: compare HEAD with index.
			diff = GetDiff(GetHeadContent, GetIndexContent);
		else if (fileStatus == FileStatus.DeletedFromWorkdir)
			diff = GetDiff(GetHeadContent, null);
		else if (fileStatus == FileStatus.DeletedFromIndex)
			diff = GetDiff(GetIndexContent, null);

		if (diff.Left != null || diff.Right != null)
			_textDiffView.ShowDiff(statusNode.Name, new TextInfo(diff.Left ?? ""), new TextInfo(diff.Right ?? ""));
	}

	record GitStashForDetailRequest(IStash Stash) : IGitStashForDetailRequest;
}
