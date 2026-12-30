namespace ATuimStudio.Extensions.Git
{
	public interface IStash : IEquatable<IStash>
	{
		ISourceRepository Repository { get; }
		string Name { get; }
		string Message { get; }
		ICommit Index { get; }
		ICommit WorkTree { get; }
		ICommit Untracked { get; }
	}
}
