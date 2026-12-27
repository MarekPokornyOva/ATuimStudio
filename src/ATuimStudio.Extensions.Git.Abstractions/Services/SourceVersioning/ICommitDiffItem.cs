namespace ATuimStudio.Extensions.Git
{

	public interface ICommitDiffItem
	{
		public ChangeKind Change { get; }
		public string Path { get; }
		public string OldPath { get; }
	}
}
