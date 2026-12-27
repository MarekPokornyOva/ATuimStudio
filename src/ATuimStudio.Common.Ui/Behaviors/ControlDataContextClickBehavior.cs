using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;
using System.Windows.Input;

namespace ATuimStudio.Common.Ui
{
	public class ControlDataContextClickBehavior : Behavior<Control>
	{
		public static readonly StyledProperty<ICommand> CommandProperty =
			 AvaloniaProperty.RegisterAttached<ControlDataContextClickBehavior, Control, ICommand>(
				  nameof(Command));

		public ICommand Command
		{
			get => GetValue(CommandProperty);
			set => SetValue(CommandProperty, value);
		}

		protected override void OnAttachedToVisualTree()
		{
			base.OnAttachedToVisualTree();
			AssociatedObject?.Tapped += Control_Tapped;
		}

		protected override void OnDetachedFromVisualTree()
		{
			base.OnDetachedFromVisualTree();
			AssociatedObject?.Tapped -= Control_Tapped;
		}

		private void Control_Tapped(object? sender, TappedEventArgs e)
		{
			object? parameter = AssociatedObject?.DataContext;
			if (parameter != null && Command?.CanExecute(parameter) == true)
				Command.Execute(parameter);
		}
	}
}
