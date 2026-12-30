using Avalonia.Data.Converters;
using System.Globalization;

namespace ATuimStudio
{
	public sealed class BoolToStringConverter : IValueConverter
	{
		public string? TrueValue { get; set; }
		public string? FalseValue { get; set; }

		public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> value is bool isTrue ? (isTrue ? TrueValue : FalseValue) : value;

		public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> throw new NotImplementedException();
	}
}
