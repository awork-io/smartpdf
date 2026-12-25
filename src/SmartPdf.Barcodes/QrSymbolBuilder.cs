namespace SmartPdf.Barcodes;

/// <summary>
/// Places function patterns and codewords in the module square and picks the mask (ISO/IEC 18004 §7.7–§7.10).
/// Coordinates are <c>[row, column]</c> from the top left.
/// </summary>
internal sealed class QrSymbolBuilder
{
    private readonly int _version;
    private readonly int _size;
    private readonly bool[,] _modules;

    // Modules that hold no data and are not masked.
    private readonly bool[,] _reserved;

    private QrSymbolBuilder(int version)
    {
        _version = version;
        _size = 17 + (4 * version);
        _modules = new bool[_size, _size];
        _reserved = new bool[_size, _size];
    }

    internal static QrMatrix Build(int version, QrErrorCorrection level, ReadOnlySpan<byte> codewords)
    {
        var builder = new QrSymbolBuilder(version);
        builder.DrawFunctionPatterns();
        builder.PlaceCodewords(codewords);

        var best = 0;
        var bestPenalty = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            builder.ApplyMask(mask);
            builder.DrawFormat(level, mask);
            var penalty = builder.Penalty();
            if (penalty < bestPenalty)
            {
                (best, bestPenalty) = (mask, penalty);
            }

            builder.ApplyMask(mask);
        }

        builder.ApplyMask(best);
        builder.DrawFormat(level, best);
        return new QrMatrix(version, level, best, builder._modules);
    }

    private void Set(int row, int column, bool dark)
    {
        _modules[row, column] = dark;
        _reserved[row, column] = true;
    }

    private void DrawFunctionPatterns()
    {
        // Timing patterns. The finder patterns overwrite their ends.
        for (var i = 0; i < _size; i++)
        {
            Set(6, i, i % 2 == 0);
            Set(i, 6, i % 2 == 0);
        }

        DrawFinder(3, 3);
        DrawFinder(3, _size - 4);
        DrawFinder(_size - 4, 3);

        var centres = AlignmentCentres();
        for (var i = 0; i < centres.Length; i++)
        {
            for (var j = 0; j < centres.Length; j++)
            {
                // Three places are taken by the finder patterns.
                if ((i == 0 && j == 0) || (i == 0 && j == centres.Length - 1) || (i == centres.Length - 1 && j == 0))
                {
                    continue;
                }

                DrawAlignment(centres[i], centres[j]);
            }
        }

        // Reserves the format modules; the real value depends on the mask.
        DrawFormat(QrErrorCorrection.L, 0);
        DrawVersion();
    }

    // A finder pattern of 7 × 7 modules and the light separator around it.
    private void DrawFinder(int centreRow, int centreColumn)
    {
        for (var y = -4; y <= 4; y++)
        {
            for (var x = -4; x <= 4; x++)
            {
                var (row, column) = (centreRow + y, centreColumn + x);
                if (row >= 0 && row < _size && column >= 0 && column < _size)
                {
                    var ring = Math.Max(Math.Abs(x), Math.Abs(y));
                    Set(row, column, ring is not (2 or 4));
                }
            }
        }
    }

    private void DrawAlignment(int centreRow, int centreColumn)
    {
        for (var y = -2; y <= 2; y++)
        {
            for (var x = -2; x <= 2; x++)
            {
                Set(centreRow + y, centreColumn + x, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
            }
        }
    }

    // The centre coordinates of ISO/IEC 18004 annex E: 6, then evenly spaced up to 7 modules before the edge.
    private int[] AlignmentCentres()
    {
        if (_version == 1)
        {
            return [];
        }

        var count = (_version / 7) + 2;
        var step = _version == 32 ? 26 : ((_version * 4) + (count * 2) + 1) / ((count * 2) - 2) * 2;
        var centres = new int[count];
        centres[0] = 6;
        for (int i = count - 1, position = _size - 7; i > 0; i--, position -= step)
        {
            centres[i] = position;
        }

        return centres;
    }

    // Both copies of the 15 bits of level and mask, protected by a (15, 5) BCH code, and the dark module.
    private void DrawFormat(QrErrorCorrection level, int mask)
    {
        var indicator = level switch
        {
            QrErrorCorrection.L => 1,
            QrErrorCorrection.M => 0,
            QrErrorCorrection.Q => 3,
            _ => 2,
        };
        var data = (indicator << 3) | mask;
        var remainder = data;
        for (var i = 0; i < 10; i++)
        {
            remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
        }

        var bits = ((data << 10) | remainder) ^ 0x5412;
        bool Bit(int i) => ((bits >> i) & 1) != 0;

        for (var i = 0; i <= 5; i++)
        {
            Set(i, 8, Bit(i));
        }

        Set(7, 8, Bit(6));
        Set(8, 8, Bit(7));
        Set(8, 7, Bit(8));
        for (var i = 9; i < 15; i++)
        {
            Set(8, 14 - i, Bit(i));
        }

        for (var i = 0; i < 8; i++)
        {
            Set(8, _size - 1 - i, Bit(i));
        }

        for (var i = 8; i < 15; i++)
        {
            Set(_size - 15 + i, 8, Bit(i));
        }

        Set(_size - 8, 8, true);
    }

    // Both copies of the 18 version bits, protected by an (18, 6) BCH code, from version 7.
    private void DrawVersion()
    {
        if (_version < 7)
        {
            return;
        }

        var remainder = _version;
        for (var i = 0; i < 12; i++)
        {
            remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
        }

        var bits = (_version << 12) | remainder;
        for (var i = 0; i < 18; i++)
        {
            var dark = ((bits >> i) & 1) != 0;
            var (near, far) = (i / 3, _size - 11 + (i % 3));
            Set(near, far, dark);
            Set(far, near, dark);
        }
    }

    // Two columns at a time from the right, up and down in turn, skipping the column of the vertical timing pattern.
    private void PlaceCodewords(ReadOnlySpan<byte> codewords)
    {
        var bit = 0;
        var upward = true;
        for (var right = _size - 1; right >= 1; right -= 2, upward = !upward)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var step = 0; step < _size; step++)
            {
                var row = upward ? _size - 1 - step : step;
                for (var column = right; column >= right - 1; column--)
                {
                    // Modules left over after the last codeword stay light.
                    if (!_reserved[row, column] && bit < codewords.Length * 8)
                    {
                        _modules[row, column] = ((codewords[bit / 8] >> (7 - (bit % 8))) & 1) != 0;
                        bit++;
                    }
                }
            }
        }
    }

    // Inverts the data modules that the mask selects. A second call undoes it.
    private void ApplyMask(int mask)
    {
        for (var row = 0; row < _size; row++)
        {
            for (var column = 0; column < _size; column++)
            {
                var invert = mask switch
                {
                    0 => (row + column) % 2 == 0,
                    1 => row % 2 == 0,
                    2 => column % 3 == 0,
                    3 => (row + column) % 3 == 0,
                    4 => ((row / 2) + (column / 3)) % 2 == 0,
                    5 => (row * column % 2) + (row * column % 3) == 0,
                    6 => ((row * column % 2) + (row * column % 3)) % 2 == 0,
                    _ => (((row + column) % 2) + (row * column % 3)) % 2 == 0,
                };
                _modules[row, column] ^= invert && !_reserved[row, column];
            }
        }
    }

    // ISO/IEC 18004 §7.8.3: long runs, 2 × 2 blocks, shapes that look like finder patterns and the share of dark modules.
    private int Penalty()
    {
        var penalty = 0;
        var dark = 0;
        for (var line = 0; line < _size; line++)
        {
            penalty += LinePenalty(line, vertical: false) + LinePenalty(line, vertical: true);
            for (var column = 0; column < _size; column++)
            {
                var module = _modules[line, column];
                dark += module ? 1 : 0;
                if (line + 1 < _size && column + 1 < _size && module == _modules[line, column + 1]
                    && module == _modules[line + 1, column] && module == _modules[line + 1, column + 1])
                {
                    penalty += 3;
                }
            }
        }

        // 10 points for every full 5 % away from half dark.
        var total = _size * _size;
        return penalty + (10 * (Math.Abs((dark * 20) - (total * 10)) / total));
    }

    // Runs of five or more modules of one colour, and 1011101 with four light modules before or after it.
    private int LinePenalty(int line, bool vertical)
    {
        // The quiet zone around the symbol is light.
        bool Dark(int i) => i >= 0 && i < _size && (vertical ? _modules[i, line] : _modules[line, i]);

        bool Light(int start) => !Dark(start) && !Dark(start + 1) && !Dark(start + 2) && !Dark(start + 3);

        var penalty = 0;
        var run = 1;
        for (var i = 1; i < _size; i++)
        {
            run = Dark(i) == Dark(i - 1) ? run + 1 : 1;
            penalty += run == 5 ? 3 : run > 5 ? 1 : 0;
        }

        for (var i = 0; i + 7 <= _size; i++)
        {
            var finderLike = Dark(i) && !Dark(i + 1) && Dark(i + 2) && Dark(i + 3) && Dark(i + 4) && !Dark(i + 5) && Dark(i + 6);
            if (finderLike && (Light(i - 4) || Light(i + 7)))
            {
                penalty += 40;
            }
        }

        return penalty;
    }
}
