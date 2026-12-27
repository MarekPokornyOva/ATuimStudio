namespace ATuimStudio.Extensions.TextDiffView
{
	public interface ITextDiffView
	{
		ITextDiffViewHandle ShowDiff(string windowTitle, TextInfo left, TextInfo right);
	}

	public record TextInfo(string Text);

	public interface ITextDiffViewHandle
	{
		void Change(TextInfo left, TextInfo right);
	}
}
