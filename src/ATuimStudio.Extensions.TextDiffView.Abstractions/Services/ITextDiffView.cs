namespace ATuimStudio.Extensions.TextDiffView
{
	public interface ITextDiffView
	{
		void ShowDiff(string windowTitle, TextInfo left, TextInfo right);
	}

	public record TextInfo(string Text);
}
