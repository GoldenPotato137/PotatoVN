using System.Globalization;
using Microsoft.UI.Xaml.Data;

namespace GalgameManager.Helpers.Converter;

/// <summary>
/// 将字节数格式化为人类可读的文件大小（如 512 B、1.2 KB、2.4 MB）
/// </summary>
public sealed class ByteSizeToStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, string language)
    {
        var bytes = value switch
        {
            long l => l,
            int i => i,
            _ => -1L,
        };
        return bytes < 0 ? string.Empty : Format(bytes);
    }

    public static string Format(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / (1024.0 * 1024.0):0.##} MB",
    };

    public object ConvertBack(object value, Type targetType, object parameter, string language) => null!;
}
