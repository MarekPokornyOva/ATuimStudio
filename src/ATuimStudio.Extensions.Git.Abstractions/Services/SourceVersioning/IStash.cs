namespace ATuimStudio.Extensions.Git
{
	public interface IStash : IEquatable<IStash>
	{
		string Name { get; }
		string Message { get; }
	}
}
