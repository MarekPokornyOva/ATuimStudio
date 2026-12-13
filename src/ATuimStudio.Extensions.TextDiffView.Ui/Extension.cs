using Microsoft.Extensions.DependencyInjection;

namespace ATuimStudio.Extensions.TextDiffView
{
	public sealed class Extension : ATuimStudio.Extensibility.UiExtension
	{
		internal const string IdTextDiffView = "TextDiffView";

		public override void RegisterServices(IServiceCollection services)
			=> services.AddSingleton<ITextDiffView, TextDiffView>();
	}
}
