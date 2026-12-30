namespace ATuimStudio.Extensions.Git
{
	public interface ISourceRepository : IDisposable
	{
		string Path { get; }
		bool IsRemoteAvailable { get; }
		IBranch Head { get; }
		IEnumerable<IBranch> GetBranches();
		IEnumerable<IStash> GetStashes();
		IEnumerable<IFileStatus> GetFilesStatus();
		IEnumerable<ICommit> GetCommits(IBranch branch);
		bool Checkout(IBranch branch);
		void Checkout(string? @ref, string path);
		void Stage(string path);
		void Unstage(string path);
		string GetCurrentBranch();
		ICommit Commit(string commitMessage, bool amend);
		IStash Stash(string commitMessage);
		void ApplyStash(IStash stash);
		void PopStash(IStash stash);
		void DropStash(IStash stash);

		void Fetch();
		IMergeResult Pull();
		IRebaseResult Rebase();
		void Push();

		Stream? GetFileContent(ICommit commit, string filepath);
		Stream? GetIndexFileContent(string filepath);
		IReadOnlyList<ICommitDiffItem> GetCommitFiles(string sha);
	}

	public static class SourceRepositoryExtensions
	{
		public static string? GetFileText(this ISourceRepository repo, ICommit commit, string filepath)
		{
			Stream? stream = repo.GetFileContent(commit, filepath);
			if (stream == null)
				return null;
			using (StreamReader reader = new StreamReader(stream))
				return reader.ReadToEnd();
		}
	}
}
