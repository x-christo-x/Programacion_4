using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TiendaVestidos.Helpers
{
    /// <summary>
    /// Generador sin dependencias externas de códigos de barras (Code 128B) y códigos QR (ISO/IEC 18004) en SVG vectorial.
    /// </summary>
    public static class CodigoTicketHelper
    {
        public static string FormatearCodigoTicket(int idAlquiler) => $"ALQ-{idAlquiler:D5}";

        public static string ExtraerCodigoDeBusqueda(string? entrada)
        {
            if (string.IsNullOrWhiteSpace(entrada)) return string.Empty;
            var trimmed = entrada.Trim();

            // Soporta escaneo si el QR/texto trae una ruta como .../ALQ-00001 o ?codigo=ALQ-00001
            var idxEq = trimmed.LastIndexOf("codigo=", StringComparison.OrdinalIgnoreCase);
            if (idxEq >= 0)
            {
                trimmed = trimmed[(idxEq + "codigo=".Length)..].Split('&')[0];
            }
            else if (trimmed.Contains('/'))
            {
                var ultimo = trimmed.TrimEnd('/').Split('/')[^1];
                if (!string.IsNullOrWhiteSpace(ultimo))
                {
                    trimmed = ultimo;
                }
            }

            return trimmed.Trim();
        }

        #region Code 128B SVG

        private static readonly string[] Code128Patterns =
        {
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
        };

        public static string GenerarCodigoBarrasSvg(string texto, int alto = 64, bool mostrarTexto = true)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;

            var valores = new List<int> { 104 }; // Start Code B
            var suma = 104;
            var pos = 1;

            foreach (var ch in texto)
            {
                var code = (int)ch;
                if (code < 32 || code > 126) code = (int)'?';
                var val = code - 32;
                valores.Add(val);
                suma += val * pos;
                pos++;
            }

            valores.Add(suma % 103); // Checksum
            valores.Add(106);        // Stop

            var quiet = 10;
            var totalModulos = quiet * 2;
            foreach (var v in valores)
            {
                foreach (var d in Code128Patterns[v])
                {
                    totalModulos += d - '0';
                }
            }

            var anchoModulo = 2;
            var anchoTotal = totalModulos * anchoModulo;
            var altoTotal = mostrarTexto ? alto + 20 : alto;

            var sb = new StringBuilder();
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {anchoTotal} {altoTotal}\" width=\"100%\" height=\"{altoTotal}\" role=\"img\" aria-label=\"Código de barras {System.Net.WebUtility.HtmlEncode(texto)}\">");
            sb.Append($"<rect width=\"{anchoTotal}\" height=\"{altoTotal}\" fill=\"#ffffff\"/>");

            var x = quiet * anchoModulo;
            foreach (var v in valores)
            {
                var patron = Code128Patterns[v];
                for (var i = 0; i < patron.Length; i++)
                {
                    var w = (patron[i] - '0') * anchoModulo;
                    if (i % 2 == 0)
                    {
                        sb.Append($"<rect x=\"{x}\" y=\"2\" width=\"{w}\" height=\"{alto - 4}\" fill=\"#111827\"/>");
                    }
                    x += w;
                }
            }

            if (mostrarTexto)
            {
                var cx = (anchoTotal / 2.0).ToString("0.##", CultureInfo.InvariantCulture);
                var ty = alto + 14;
                sb.Append($"<text x=\"{cx}\" y=\"{ty}\" text-anchor=\"middle\" font-family=\"Consolas, 'Courier New', monospace\" font-size=\"13\" font-weight=\"700\" letter-spacing=\"1.5\" fill=\"#111827\">{System.Net.WebUtility.HtmlEncode(texto)}</text>");
            }

            sb.Append("</svg>");
            return sb.ToString();
        }

        #endregion

        #region QR Code SVG (ISO/IEC 18004 - Byte mode, ECC M)

        private static readonly (int TotalCodewords, int EccPerBlock, int G1Blocks, int G1Data, int G2Blocks, int G2Data)[] QrSpecsM =
        {
            (0, 0, 0, 0, 0, 0),       // 0 unused
            (26, 10, 1, 16, 0, 0),    // V1-M (max 14 bytes)
            (44, 16, 1, 28, 0, 0),    // V2-M (max 26 bytes)
            (70, 26, 1, 44, 0, 0),    // V3-M (max 42 bytes)
            (100, 18, 2, 32, 0, 0),   // V4-M (max 62 bytes)
            (134, 24, 2, 43, 0, 0),   // V5-M (max 84 bytes)
            (172, 16, 4, 27, 0, 0),   // V6-M (max 106 bytes)
            (196, 18, 4, 31, 0, 0),   // V7-M (max 122 bytes)
            (242, 22, 2, 38, 2, 39),  // V8-M (max 152 bytes)
            (292, 22, 3, 36, 2, 37),  // V9-M (max 180 bytes)
        };

        private static readonly int[][] AlignmentLocations =
        {
            Array.Empty<int>(),
            Array.Empty<int>(),       // V1
            new[] { 6, 18 },          // V2
            new[] { 6, 22 },          // V3
            new[] { 6, 26 },          // V4
            new[] { 6, 30 },          // V5
            new[] { 6, 34 },          // V6
            new[] { 6, 22, 38 },      // V7
            new[] { 6, 24, 42 },      // V8
            new[] { 6, 26, 46 },      // V9
        };

        public static string GenerarQrSvg(string texto, int tamanoPx = 150)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;

            var payload = Encoding.UTF8.GetBytes(texto);
            var version = 1;
            while (version < QrSpecsM.Length)
            {
                var spec = QrSpecsM[version];
                var dataCapBytes = spec.G1Blocks * spec.G1Data + spec.G2Blocks * spec.G2Data;
                var requiredBits = 4 + 8 + payload.Length * 8;
                if (requiredBits <= dataCapBytes * 8) break;
                version++;
            }

            if (version >= QrSpecsM.Length)
            {
                // Recortar si excediera V9 (~180 bytes)
                Array.Resize(ref payload, 180);
                version = QrSpecsM.Length - 1;
            }

            var s = QrSpecsM[version];
            var totalDataBytes = s.G1Blocks * s.G1Data + s.G2Blocks * s.G2Data;

            // Bitstream
            var bits = new List<int>(totalDataBytes * 8);
            void AppendBits(int value, int count)
            {
                for (var i = count - 1; i >= 0; i--)
                    bits.Add((value >> i) & 1);
            }

            AppendBits(0b0100, 4); // Byte mode
            AppendBits(payload.Length, 8); // Char count (V1-V9)
            foreach (var b in payload) AppendBits(b, 8);

            var capacityBits = totalDataBytes * 8;
            var terminator = Math.Min(4, capacityBits - bits.Count);
            for (var i = 0; i < terminator; i++) bits.Add(0);
            while (bits.Count % 8 != 0) bits.Add(0);

            var padToggle = true;
            while (bits.Count < capacityBits)
            {
                AppendBits(padToggle ? 0xEC : 0x11, 8);
                padToggle = !padToggle;
            }

            var dataBytes = new byte[totalDataBytes];
            for (var i = 0; i < totalDataBytes; i++)
            {
                byte val = 0;
                for (var b = 0; b < 8; b++)
                    val = (byte)((val << 1) | bits[i * 8 + b]);
                dataBytes[i] = val;
            }

            // Split blocks + compute RS ECC
            var dataBlocks = new List<byte[]>();
            var eccBlocks = new List<byte[]>();
            var offset = 0;
            for (var i = 0; i < s.G1Blocks; i++)
            {
                var block = new byte[s.G1Data];
                Array.Copy(dataBytes, offset, block, 0, s.G1Data);
                offset += s.G1Data;
                dataBlocks.Add(block);
                eccBlocks.Add(ComputeReedSolomon(block, s.EccPerBlock));
            }
            for (var i = 0; i < s.G2Blocks; i++)
            {
                var block = new byte[s.G2Data];
                Array.Copy(dataBytes, offset, block, 0, s.G2Data);
                offset += s.G2Data;
                dataBlocks.Add(block);
                eccBlocks.Add(ComputeReedSolomon(block, s.EccPerBlock));
            }

            // Interleave
            var finalCodewords = new List<byte>(s.TotalCodewords);
            var maxDataLen = Math.Max(s.G1Data, s.G2Data);
            for (var i = 0; i < maxDataLen; i++)
            {
                foreach (var b in dataBlocks)
                    if (i < b.Length) finalCodewords.Add(b[i]);
            }
            for (var i = 0; i < s.EccPerBlock; i++)
            {
                foreach (var e in eccBlocks)
                    finalCodewords.Add(e[i]);
            }

            var size = version * 4 + 17;
            var modules = new bool[size, size];
            var isFunction = new bool[size, size];

            void SetFunction(int r, int c, bool dark)
            {
                if (r >= 0 && r < size && c >= 0 && c < size)
                {
                    modules[r, c] = dark;
                    isFunction[r, c] = true;
                }
            }

            void DrawFinder(int top, int left)
            {
                for (var dr = -1; dr <= 7; dr++)
                {
                    for (var dc = -1; dc <= 7; dc++)
                    {
                        var r = top + dr;
                        var c = left + dc;
                        if (r < 0 || r >= size || c < 0 || c >= size) continue;
                        var inBorder = dr == -1 || dr == 7 || dc == -1 || dc == 7;
                        var dark = !inBorder && (
                            dr == 0 || dr == 6 || dc == 0 || dc == 6 ||
                            (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                        SetFunction(r, c, dark);
                    }
                }
            }

            DrawFinder(0, 0);
            DrawFinder(0, size - 7);
            DrawFinder(size - 7, 0);

            // Alignment patterns
            var align = AlignmentLocations[version];
            for (var i = 0; i < align.Length; i++)
            {
                for (var j = 0; j < align.Length; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == align.Length - 1) || (i == align.Length - 1 && j == 0))
                        continue;
                    var cr = align[i];
                    var cc = align[j];
                    for (var dr = -2; dr <= 2; dr++)
                    {
                        for (var dc = -2; dc <= 2; dc++)
                        {
                            var dark = Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1;
                            SetFunction(cr + dr, cc + dc, dark);
                        }
                    }
                }
            }

            // Timing patterns
            for (var i = 8; i < size - 8; i++)
            {
                var dark = i % 2 == 0;
                if (!isFunction[6, i]) SetFunction(6, i, dark);
                if (!isFunction[i, 6]) SetFunction(i, 6, dark);
            }

            // Dark module & reserve format info
            SetFunction(size - 8, 8, true);
            for (var i = 0; i < 9; i++)
            {
                if (i != 6)
                {
                    isFunction[8, i] = true;
                    isFunction[i, 8] = true;
                }
            }
            for (var i = 0; i < 8; i++)
            {
                isFunction[8, size - 1 - i] = true;
                if (i < 7) isFunction[size - 1 - i, 8] = true;
            }
            if (version >= 7)
            {
                // Reserve version info
                var verBits = ComputeVersionBits(version);
                for (var i = 0; i < 18; i++)
                {
                    var bit = ((verBits >> i) & 1) == 1;
                    var a = size - 11 + i % 3;
                    var b = i / 3;
                    SetFunction(a, b, bit);
                    SetFunction(b, a, bit);
                }
            }

            // Place data bits
            var bitIdx = 0;
            var totalDataBits = finalCodewords.Count * 8;
            for (var right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (var vert = 0; vert < size; vert++)
                {
                    for (var j = 0; j < 2; j++)
                    {
                        var col = right - j;
                        var upward = ((right + 1) & 2) == 0;
                        var row = upward ? size - 1 - vert : vert;
                        if (!isFunction[row, col])
                        {
                            var dark = false;
                            if (bitIdx < totalDataBits)
                            {
                                dark = ((finalCodewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) == 1;
                                bitIdx++;
                            }
                            modules[row, col] = dark;
                        }
                    }
                }
            }

            // Choose best mask
            var bestMask = 0;
            var bestPenalty = int.MaxValue;
            for (var mask = 0; mask < 8; mask++)
            {
                var candidate = (bool[,])modules.Clone();
                ApplyMask(candidate, isFunction, size, mask);
                DrawFormatBits(candidate, size, mask);
                var penalty = ComputePenalty(candidate, size);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestMask = mask;
                }
            }

            ApplyMask(modules, isFunction, size, bestMask);
            DrawFormatBits(modules, size, bestMask);

            // Render SVG with quiet zone = 3
            var quiet = 3;
            var totalDim = size + quiet * 2;
            var sb = new StringBuilder();
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalDim} {totalDim}\" width=\"{tamanoPx}\" height=\"{tamanoPx}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"Código QR {System.Net.WebUtility.HtmlEncode(texto)}\">");
            sb.Append($"<rect width=\"{totalDim}\" height=\"{totalDim}\" fill=\"#ffffff\"/>");
            sb.Append("<path d=\"");
            for (var r = 0; r < size; r++)
            {
                for (var c = 0; c < size; c++)
                {
                    if (modules[r, c])
                    {
                        sb.Append($"M{c + quiet},{r + quiet}h1v1h-1z");
                    }
                }
            }
            sb.Append("\" fill=\"#111827\"/></svg>");
            return sb.ToString();
        }

        private static byte[] ComputeReedSolomon(byte[] data, int eccCount)
        {
            var gen = new byte[eccCount];
            gen[eccCount - 1] = 1;
            var root = 1;
            for (var i = 0; i < eccCount; i++)
            {
                for (var j = 0; j < eccCount; j++)
                {
                    gen[j] = GfMul(gen[j], (byte)root);
                    if (j + 1 < eccCount) gen[j] ^= gen[j + 1];
                }
                root = GfMul((byte)root, 2);
            }

            var result = new byte[eccCount];
            foreach (var b in data)
            {
                var factor = (byte)(b ^ result[0]);
                Array.Copy(result, 1, result, 0, eccCount - 1);
                result[eccCount - 1] = 0;
                for (var j = 0; j < eccCount; j++)
                    result[j] ^= GfMul(gen[j], factor);
            }
            return result;
        }

        private static byte GfMul(byte x, byte y)
        {
            var z = 0;
            for (var i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static int ComputeVersionBits(int version)
        {
            var rem = version;
            for (var i = 0; i < 12; i++)
                rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            return (version << 12) | rem;
        }

        private static void DrawFormatBits(bool[,] m, int size, int mask)
        {
            // ECC M = 00 -> data = (0b00 << 3) | mask
            var data = mask;
            var rem = data;
            for (var i = 0; i < 10; i++)
                rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            var bits = ((data << 10) | rem) ^ 0x5412;

            for (var i = 0; i <= 5; i++) m[8, i] = ((bits >> i) & 1) == 1;
            m[8, 7] = ((bits >> 6) & 1) == 1;
            m[8, 8] = ((bits >> 7) & 1) == 1;
            m[7, 8] = ((bits >> 8) & 1) == 1;
            for (var i = 9; i < 15; i++) m[14 - i, 8] = ((bits >> i) & 1) == 1;

            for (var i = 0; i < 8; i++) m[8, size - 1 - i] = ((bits >> i) & 1) == 1;
            for (var i = 8; i < 15; i++) m[size - 15 + i, 8] = ((bits >> i) & 1) == 1;
        }

        private static void ApplyMask(bool[,] m, bool[,] isFunc, int size, int mask)
        {
            for (var r = 0; r < size; r++)
            {
                for (var c = 0; c < size; c++)
                {
                    if (isFunc[r, c]) continue;
                    var invert = mask switch
                    {
                        0 => (r + c) % 2 == 0,
                        1 => r % 2 == 0,
                        2 => c % 3 == 0,
                        3 => (r + c) % 3 == 0,
                        4 => (r / 2 + c / 3) % 2 == 0,
                        5 => r * c % 2 + r * c % 3 == 0,
                        6 => (r * c % 2 + r * c % 3) % 2 == 0,
                        7 => ((r + c) % 2 + r * c % 3) % 2 == 0,
                        _ => false
                    };
                    if (invert) m[r, c] = !m[r, c];
                }
            }
        }

        private static int ComputePenalty(bool[,] m, int size)
        {
            var penalty = 0;
            // Rule 1: horizontal & vertical runs >= 5
            for (var r = 0; r < size; r++)
            {
                var runH = 1;
                var runV = 1;
                for (var c = 1; c < size; c++)
                {
                    if (m[r, c] == m[r, c - 1]) runH++;
                    else { if (runH >= 5) penalty += runH - 2; runH = 1; }

                    if (m[c, r] == m[c - 1, r]) runV++;
                    else { if (runV >= 5) penalty += runV - 2; runV = 1; }
                }
                if (runH >= 5) penalty += runH - 2;
                if (runV >= 5) penalty += runV - 2;
            }
            // Rule 2: 2x2 blocks
            for (var r = 0; r < size - 1; r++)
                for (var c = 0; c < size - 1; c++)
                    if (m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c] && m[r, c] == m[r + 1, c + 1])
                        penalty += 3;
            // Rule 4: dark ratio
            var dark = 0;
            for (var r = 0; r < size; r++)
                for (var c = 0; c < size; c++)
                    if (m[r, c]) dark++;
            var total = size * size;
            var k = Math.Abs(dark * 20 - total * 10) / total;
            penalty += k * 10;
            return penalty;
        }

        #endregion
    }
}
