using System.Text;

namespace SchoolTrack.Shared.Barcodes;

/// <summary>
/// Pure C# ISO/IEC 15417 Code 128 (Set B) linear 1D barcode encoder and crisp SVG generator.
/// Generates scannable horizontal-line linear barcodes from opaque public student tokens without external dependencies.
/// </summary>
public static class Code128BarcodeGenerator
{
    private const int StartCodeB = 104;
    private const int StartCodeC = 105;
    private const int StopCode = 106;

    // Standard Code 128 bar/space module widths (0..106)
    private static readonly string[] Patterns =
    [
        "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213",
        "221312","231212","112232","122132","122231","113222","123122","123221","223211","221132",
        "221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
        "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313",
        "231113","231311","112133","112331","132131","113123","113321","133121","313121","211331",
        "231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
        "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214",
        "112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
        "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
        "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141",
        "114131","311141","411131","211412","211214","211232","2331112"
    ];

    /// <summary>
    /// Encodes a Code 128 string into module widths (bar, space, bar, space...).
    /// Automatically uses double-density Code 128 Set C for even-length numeric tokens, making bars ~2.3x thicker on small ID cards.
    /// </summary>
    public static int[] EncodeModules(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Barcode token cannot be empty.", nameof(value));

        var codes = new List<int>();
        int checksum;

        bool isNumericEven = value.Length >= 4 && value.Length % 2 == 0 && value.All(char.IsAsciiDigit);
        if (isNumericEven)
        {
            codes.Add(StartCodeC);
            checksum = StartCodeC;
            int symbolIndex = 1;
            for (int i = 0; i < value.Length; i += 2)
            {
                int code = ((value[i] - '0') * 10) + (value[i + 1] - '0');
                codes.Add(code);
                checksum += code * symbolIndex;
                symbolIndex++;
            }
        }
        else
        {
            codes.Add(StartCodeB);
            checksum = StartCodeB;
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (ch < 32 || ch > 126)
                    throw new ArgumentException($"Unsupported Code 128B character '{ch}' at position {i}.", nameof(value));

                int code = ch - 32;
                codes.Add(code);
                checksum += code * (i + 1);
            }
        }

        codes.Add(checksum % 103);
        codes.Add(StopCode);

        var modules = new List<int>(codes.Count * 6 + 2);
        foreach (var c in codes)
        {
            foreach (var digit in Patterns[c])
            {
                modules.Add(digit - '0');
            }
        }

        return modules.ToArray();
    }

    /// <summary>
    /// Generates a crisp, quiet-zone-compliant SVG Code 128 linear barcode ready for inline display, print, or download.
    /// </summary>
    public static string GenerateSvg(string value, int height = 76, int quietZoneModules = 14, bool showText = true)
    {
        var modules = EncodeModules(value);
        int totalWidthModules = modules.Sum() + (quietZoneModules * 2);
        int barHeight = showText ? Math.Max(36, height - 16) : height;
        int totalHeight = height;

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalWidthModules} {totalHeight}\" width=\"100%\" height=\"{totalHeight}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"Code 128 Barcode {System.Net.WebUtility.HtmlEncode(value)}\">");
        sb.Append($"<rect x=\"0\" y=\"0\" width=\"{totalWidthModules}\" height=\"{totalHeight}\" fill=\"#ffffff\"/>");

        int x = quietZoneModules;
        for (int i = 0; i < modules.Length; i++)
        {
            int w = modules[i];
            bool isBar = (i % 2) == 0;
            if (isBar)
            {
                sb.Append($"<rect x=\"{x}\" y=\"4\" width=\"{w}\" height=\"{barHeight}\" fill=\"#111827\"/>");
            }
            x += w;
        }

        if (showText)
        {
            int centerX = totalWidthModules / 2;
            int textY = totalHeight - 3;
            var encodedLabel = System.Net.WebUtility.HtmlEncode(value);
            sb.Append($"<text x=\"{centerX}\" y=\"{textY}\" text-anchor=\"middle\" font-family=\"monospace\" font-size=\"9\" font-weight=\"700\" letter-spacing=\"1.5\" fill=\"#1f2937\">{encodedLabel}</text>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }
}
