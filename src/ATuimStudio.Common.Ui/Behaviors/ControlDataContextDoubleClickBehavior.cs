using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;
using System.Windows.Input;

namespace ATuimStudio.Common.Ui
{
	public class ControlDataContextDoubleClickBehavior : Behavior<Control>
	{
		public static readonly StyledProperty<ICommand> CommandProperty =
			 AvaloniaProperty.RegisterAttached<ControlDataContextDoubleClickBehavior, Control, ICommand>(
				  nameof(Command));

		public ICommand Command
		{
			get => GetValue(CommandProperty);
			set => SetValue(CommandProperty, value);
		}

		protected override void OnAttachedToVisualTree()
		{
			base.OnAttachedToVisualTree();
			AssociatedObject?.DoubleTapped += Control_DoubleTapped;
		}

		protected override void OnDetachedFromVisualTree()
		{
			base.OnDetachedFromVisualTree();
			AssociatedObject?.DoubleTapped -= Control_DoubleTapped;
		}

		private void Control_DoubleTapped(object? sender, TappedEventArgs e)
		{
			object? parameter = AssociatedObject?.DataContext;
			if (parameter != null && Command?.CanExecute(parameter) == true)
				Command.Execute(parameter);
		}
	}
}
