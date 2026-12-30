using ATuimStudio.Extensions.Core;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;

namespace ATuimStudio.Extensions.Git
{
	sealed class GitSourceRepository : ISourceRepository
	{
		readonly Repository _repo;
		readonly ITimeProvider _timeProvider;
		readonly CredentialsHandler? _credentialsHandler = default;

		public GitSourceRepository(string path, ITimeProvider timeProvider)
		{
			Path = path;
			_repo = new Repository(path);
			_timeProvider = timeProvider;
		}

		public void Dispose()
		{
			_repo.Dispose();
		}

		public string Path { get; }

		public IEnumerable<IBranch> GetBranches()
			=> _repo.Branches
				.Where(static x => !x.IsRemote || x.CanonicalName != $"refs/remotes/{x.RemoteName}/HEAD")
				.Select(x => new Branch(this, x));

		public IEnumerable<IStash> GetStashes()
			=> _repo.Stashes
				.Select(x => new StashItem(this, x));

		public string GetCurrentBranch()
			=> _repo.Head.FriendlyName;

		public IEnumerable<IFileStatus> GetFilesStatus()
			=> _repo.RetrieveStatus().Select(static x => new FileStatus(x.FilePath, (ATuimStudio.Extensions.Git.FileStatus)x.State));

		public IEnumerable<ICommit> GetCommits(IBranch branch)
		{
			Branch b = EnsureType(branch);
			return CommitItem.MapCollection(this, _repo.Commits.QueryBy(new CommitFilter
			{
				SortBy = CommitSortStrategies.Topological,
				IncludeReachableFrom = b.Raw
			}));
		}

		Branch? _head;
		public IBranch Head
		{
			get
			{
				if (_head == null || _head.Raw != _repo.Head)
					_head = new Branch(this, _repo.Head);
				return _head;
			}
		}

		public bool Checkout(IBranch branch)
		{
			Branch b = EnsureType(branch);
			try
			{
				Commands.Checkout(_repo, b.Raw);
			}
			catch (CheckoutConflictException)
			{
				return false;
			}
			return true;
		}

		static string SanitizePath(string path)
			=> path == "" ? "*" : path;

		public void Checkout(string? @ref, string path)
			=> _repo.CheckoutPaths(@ref ?? _repo.Head.FriendlyName, [SanitizePath(path)], new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });

		public void Stage(string path)
			=> Commands.Stage(_repo, SanitizePath(path));

		public void Unstage(string path)
			=> Commands.Unstage(_repo, SanitizePath(path));

		public ICommit Commit(string message, bool amend)
		{
			LibGit2Sharp.Signature sig = CreateDefaultSignature();
			return new CommitItem(this, _repo.Commit(message, sig, sig, new CommitOptions { AmendPreviousCommit = amend }));
		}

		public IStash Stash(string commitMessage)
		{
			LibGit2Sharp.Signature sig = CreateDefaultSignature();
			return new StashItem(this, _repo.Stashes.Add(sig, commitMessage, StashModifiers.IncludeUntracked));
		}

		public void ApplyStash(IStash stash)
			=> _repo.Stashes.Apply(StashIndex(stash));

		public void PopStash(IStash stash)
			=> _repo.Stashes.Pop(StashIndex(stash));

		public void DropStash(IStash stash)
			=> _repo.Stashes.Remove(StashIndex(stash));

		int StashIndex(IStash stash)
		{
			string stashSha = EnsureType(stash).Raw.WorkTree.Sha;

			int index = 0;
			foreach (Stash item in _repo.Stashes)
			{
				if (CommitItem.EqualSha(item.WorkTree.Sha, stashSha))
					return index;
				index++;
			}
			throw new InvalidOperationException("Stash not found.");
		}

		readonly string[] _configUserParts = ["user", ""];
		(string name, string email) GetDefaultIdentity()
		{
			string[] parts = _configUserParts;
			parts[1] = "name";
			string name = _repo.Config.Get<string>(parts).Value;
			parts[1] = "email";
			string email = _repo.Config.Get<string>(parts).Value;
			return (name, email);
		}

		LibGit2Sharp.Signature CreateDefaultSignature()
		{
			(string name, string email) = GetDefaultIdentity();
			return new LibGit2Sharp.Signature(name, email, _timeProvider.UtcNow);
		}

		LibGit2Sharp.Identity CreateDefaultIdentity()
		{
			(string name, string email) = GetDefaultIdentity();
			return new LibGit2Sharp.Identity(name, email);
		}

		static Branch EnsureType(IBranch value)
			=> EnsureType<IBranch, Branch>(value);

		static CommitItem EnsureType(ICommit value)
			=> EnsureType<ICommit, CommitItem>(value);

		static StashItem EnsureType(IStash value)
			=> EnsureType<IStash, StashItem>(value);

		static TOut EnsureType<TIn, TOut>(TIn value) where TIn : class where TOut : TIn
		{
			if (value is not TOut res)
				throw new InvalidOperationException("Invalid implementation.");
			return res;
		}

		#region remote
		public bool IsRemoteAvailable => !_repo.Info.IsHeadDetached && _repo.Head.IsTracking && _repo.Head.RemoteName is not null;

		public void Fetch()
		{
			Remote remote = GetTrackedRemote();
			IEnumerable<string> refSpecs = remote.FetchRefSpecs.Select(static x => x.Specification);
			Commands.Fetch(_repo, remote.Name, refSpecs, CreateFetchOptions(), string.Empty);
		}

		public IMergeResult Pull()
		{
			EnsureRemoteAvailable();
			PullOptions options = new PullOptions { FetchOptions = CreateFetchOptions() };
			return new MergeResult(Commands.Pull(_repo, CreateDefaultSignature(), options));
		}

		public IRebaseResult Rebase()
		{
			EnsureRemoteAvailable();
			LibGit2Sharp.Branch head = _repo.Head;
			LibGit2Sharp.Branch upstream = head.TrackedBranch;
			RebaseOptions options = new RebaseOptions();
			return new RebaseResult(_repo.Rebase.Start(head, upstream, null, CreateDefaultIdentity(), options));
		}

		public void Push()
		{
			var remote = GetTrackedRemote();
			_repo.Network.Push(remote, _repo.Head.CanonicalName, CreatePushOptions());
		}

		Remote GetTrackedRemote()
		{
			EnsureRemoteAvailable();
			return _repo.Network.Remotes[_repo.Head.RemoteName];
		}

		void EnsureRemoteAvailable()
		{
			if (!IsRemoteAvailable)
				throw new InvalidOperationException(
					 "HEAD does not track a remote branch. Remote operations are not available.");
		}

		FetchOptions CreateFetchOptions()
		{
			FetchOptions options = new FetchOptions();
			ApplyCredentials(options);
			return options;
		}

		PushOptions CreatePushOptions()
		{
			PushOptions options = new PushOptions();
			ApplyCredentials(options);
			return options;
		}

		void ApplyCredentials(FetchOptionsBase options)
		{
			if (_credentialsHandler is not null)
				options.CredentialsProvider = _credentialsHandler;
		}

		void ApplyCredentials(PushOptions options)
		{
			if (_credentialsHandler is not null)
				options.CredentialsProvider = _credentialsHandler;
		}
		#endregion remote

		public Stream? GetFileContent(ICommit commit, string filepath)
		{
			TreeEntry? entry = EnsureType(commit).Raw[filepath.Replace('\\', '/')];
			if (entry?.Target is not Blob committedBlob)
				return null;
			return committedBlob.GetContentStream();
		}

		public Stream? GetIndexFileContent(string filepath)
		{
			IndexEntry? entry = _repo.Index[filepath.Replace('\\', '/')];
			if (entry == null)
				return null;
			Blob blob = _repo.Lookup<Blob>(entry.Id);
			return blob.GetContentStream();
		}

		public IReadOnlyList<ICommitDiffItem> GetCommitFiles(string sha)
		{
			Commit commit = _repo.Lookup<Commit>(sha);

			using (TreeChanges treeChanges = _repo.Diff.Compare<TreeChanges>(commit.Parents.FirstOrDefault()?.Tree, commit.Tree))
			{
				ICommitDiffItem[] result = new ICommitDiffItem[treeChanges.Count];
				int a = 0;
				foreach (TreeEntryChanges item in treeChanges)
					result[a++] = new CommitDiffItem((ChangeKind)item.Status, item.Path, item.OldPath);
				return result;
			}
		}

		#region interface implementations
		sealed class Branch : IBranch
		{
			readonly ISourceRepository _repository;
			readonly LibGit2Sharp.Branch _raw;
			internal Branch(ISourceRepository repository, LibGit2Sharp.Branch raw)
			{
				_repository = repository;
				_raw = raw;
			}

			internal LibGit2Sharp.Branch Raw => _raw;

			public string Name => _raw.FriendlyName;
			public bool IsRemote => _raw.IsRemote;

			bool _remoteTaken;
			IBranch? _remote;
			public IBranch? GetRemote()
			{
				if (!_remoteTaken)
				{
					LibGit2Sharp.Branch? remote = _raw.TrackedBranch;
					_remote = remote == null ? null : remote == _raw ? this : new Branch(_repository, remote);
					_remoteTaken = true;
				}
				return _remote;
			}

			ICommit? _tip;
			public ICommit Tip => _tip ??= new CommitItem(_repository, _raw.Tip);

			public bool Equals(IBranch? other)
				=> other is Branch b && b._raw.CanonicalName.Equals(_raw.CanonicalName);

			public override bool Equals(object? obj)
				=> Equals(obj as IBranch);

			public override int GetHashCode()
				=> _raw.GetHashCode();
		}

		sealed class CommitItem : ICommit
		{
			readonly ISourceRepository _repository;
			readonly LibGit2Sharp.Commit _raw;
			internal CommitItem(ISourceRepository repository, LibGit2Sharp.Commit raw)
			{
				_repository = repository;
				_raw = raw;
			}

			public ISourceRepository Repository => _repository;

			internal LibGit2Sharp.Commit Raw => _raw;

			internal static IEnumerable<ICommit> MapCollection(ISourceRepository repository, IEnumerable<Commit> commits)
				=> commits.Select(x => new CommitItem(repository, x));

			public bool Equals(ICommit? other)
				=> other is CommitItem c && EqualSha(c._raw.Sha, _raw.Sha);

			private static bool Equal(LibGit2Sharp.Commit? x, LibGit2Sharp.Commit? y)
				=> EqualSha(x?.Sha, y?.Sha);

			internal static bool EqualSha(string? x, string? y)
				=> x.EqualsOrdinal(y);

			public override bool Equals(object? obj)
				=> Equals(obj as ICommit);

			public override int GetHashCode()
				=> _raw.GetHashCode();

			public string Sha => _raw.Sha;
			public string Message => _raw.Message;
			public DateTimeOffset When => _raw.Committer.When;
			ISignature? _author;
			public ISignature Author => _author ??= new Signature(_raw.Author.Name, _raw.Author.Email);

			public bool IsHead(IBranch branch)
				=> Equal(EnsureType(branch).Raw.Tip, _raw);

			IReadOnlyList<ICommit>? _parents;
			public IReadOnlyList<ICommit> Parents => _parents ??= [.. MapCollection(_repository, _raw.Parents)];
		}

		sealed record Signature(string Name, string Email) : ISignature;

		sealed record FileStatus(string Path, ATuimStudio.Extensions.Git.FileStatus Status) : IFileStatus;

		sealed class MergeResult : IMergeResult
		{
			readonly LibGit2Sharp.MergeResult _raw;
			internal MergeResult(LibGit2Sharp.MergeResult raw)
			{
				_raw = raw;
			}

			public MergeStatus Status => (MergeStatus)_raw.Status;
		}

		sealed class RebaseResult : IRebaseResult
		{
			readonly LibGit2Sharp.RebaseResult _raw;
			internal RebaseResult(LibGit2Sharp.RebaseResult raw)
			{
				_raw = raw;
			}
		}

		sealed record CommitDiffItem(ChangeKind Change, string Path, string OldPath) : ICommitDiffItem;

		sealed class StashItem : IStash
		{
			readonly ISourceRepository _repository;
			readonly Stash _raw;
			internal Stash Raw => _raw;
			public StashItem(ISourceRepository repository, Stash raw)
			{
				_repository = repository;
				_raw = raw;
			}

			public ISourceRepository Repository => _repository;

			public string Name => _raw.FriendlyName;
			public string Message => _raw.WorkTree.MessageShort;

			ICommit? _index;
			public ICommit Index => _index ??= new CommitItem(_repository, _raw.Index);
			ICommit? _workTree;
			public ICommit WorkTree => _workTree ??= new CommitItem(_repository, _raw.WorkTree);
			ICommit? _untracked;
			public ICommit Untracked => _untracked ??= new CommitItem(_repository, _raw.Untracked);

			public bool Equals(IStash? other)
				=> other is StashItem s && CommitItem.EqualSha(_raw.WorkTree.Sha, s._raw.WorkTree.Sha);
		}
		#endregion interface implementations
	}
}