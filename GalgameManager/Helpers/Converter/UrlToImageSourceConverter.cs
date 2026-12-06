using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GalgameManager.Helpers.Converter;

/// <summary>
/// 将 http(s) URL 字符串转换为 BitmapImage；为空或非法时返回 null（供 PersonPicture 回退首字母头像或隐藏空图）
/// </summary>
public sealed class UrlToImageSourceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, string language)
    {
        if (value is not string raw || string.IsNullOrWhiteSpace(raw))
            return null;
        if (Uri.TryCreate(raw.Trim(), UriKind.Absolute, out Uri? uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                return new BitmapImage(uri);
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => null!;
}
