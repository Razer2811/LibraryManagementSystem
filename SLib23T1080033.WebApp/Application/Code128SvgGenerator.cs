using System.Text;

namespace SLib23T1080033.WebApp.Application;

/// <summary>
/// Tạo mã vạch chuẩn Code 128B dạng SVG (không phụ thuộc CDN/thư viện ngoài, sắc nét khi in).
/// </summary>
public static class Code128SvgGenerator
{
    private const int StartCodeB = 104;
    private const int StopCode = 106;
    private const int QuietZoneModules = 10;

    // Bảng mẫu độ rộng vạch/khoảng trống chuẩn ISO/IEC 15417 (Code 128, giá trị 0..106).
    private static readonly string[] Patterns =
    [
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312",
        "132212", "221213", "221312", "231212", "112232", "122132", "122231", "113222",
        "123122", "123221", "223211", "221132", "221231", "213212", "223112", "312131",
        "311222", "321122", "321221", "312212", "322112", "322211", "212123", "212321",
        "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121",
        "313121", "211331", "231131", "213113", "213311", "213131", "311123", "311321",
        "331121", "312113", "312311", "332111", "314111", "221411", "431111", "111224",
        "111422", "121124", "121421", "141122", "141221", "112214", "112412", "122114",
        "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112",
        "421211", "212141", "214121", "412121", "111143", "111341", "131141", "114113",
        "114311", "411113", "411311", "113141", "114131", "311141", "411131", "211412",
        "211214", "211232", "2331112"
    ];

    public static string RenderSvg(string text, int barHeight = 46)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var codes = new List<int>(text.Length + 3) { StartCodeB };
        var checksum = StartCodeB;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch < 32 || ch > 126)
                continue;

            var value = ch - 32;
            codes.Add(value);
            checksum += value * (codes.Count - 1);
        }

        if (codes.Count == 1)
            return string.Empty;

        codes.Add(checksum % 103);
        codes.Add(StopCode);

        var x = QuietZoneModules;
        var rects = new StringBuilder(codes.Count * 96);

        foreach (var code in codes)
        {
            var pattern = Patterns[code];
            for (var j = 0; j < pattern.Length; j++)
            {
                var width = pattern[j] - '0';
                if ((j & 1) == 0)
                {
                    rects.Append("<rect x=\"").Append(x)
                         .Append("\" y=\"0\" width=\"").Append(width)
                         .Append("\" height=\"").Append(barHeight)
                         .Append("\" />");
                }
                x += width;
            }
        }

        var totalWidth = x + QuietZoneModules;
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalWidth} {barHeight}\" class=\"slib-barcode-svg\" role=\"img\" aria-label=\"Mã vạch {System.Net.WebUtility.HtmlEncode(text)}\" shape-rendering=\"crispEdges\" fill=\"#000\">{rects}</svg>";
    }
}
