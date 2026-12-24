namespace SmartPdf.Core.Text;

/// <summary>Rules P2 to I2 of UAX #9 for one paragraph. Rule names in comments are those of the standard.</summary>
internal ref struct BidiResolver
{
    private const int MaxDepth = 125;
    private const int MaxBrackets = 63;

    private readonly ReadOnlySpan<int> _codePoints;
    private readonly ReadOnlySpan<BidiClass> _original;
    private readonly Span<byte> _levels;
    private readonly BidiClass[] _types;

    // BD9: the index of the matching PDI of an isolate initiator and the reverse, or -1.
    private readonly int[] _match;

    private BidiResolver(ReadOnlySpan<int> codePoints, ReadOnlySpan<BidiClass> original, Span<byte> levels)
    {
        _codePoints = codePoints;
        _original = original;
        _levels = levels;
        _types = original.ToArray();
        _match = MatchIsolates(original);
    }

    /// <summary>Resolves the level of every character of a paragraph and returns the paragraph level.</summary>
    /// <param name="codePoints">The characters.</param>
    /// <param name="classes">Their bidirectional classes.</param>
    /// <param name="paragraphLevel">The paragraph level, or <c>null</c> to determine it.</param>
    /// <param name="levels">Receives the levels.</param>
    internal static int Resolve(ReadOnlySpan<int> codePoints, ReadOnlySpan<BidiClass> classes, int? paragraphLevel, Span<byte> levels)
    {
        var resolver = new BidiResolver(codePoints, classes, levels);
        var level = paragraphLevel ?? resolver.FirstStrong(0, classes.Length);
        resolver.ResolveExplicit(level);
        resolver.ResolveSequences(level);

        // Removed characters take the level of the character before them.
        var previous = (byte)level;
        for (var i = 0; i < classes.Length; i++)
        {
            if (IsRemoved(classes[i]))
            {
                levels[i] = previous;
            }

            previous = levels[i];
        }

        return level;
    }

    private static bool IsRemoved(BidiClass type) =>
        type is BidiClass.RLE or BidiClass.LRE or BidiClass.RLO or BidiClass.LRO or BidiClass.PDF or BidiClass.BN;

    private static bool IsIsolateInitiator(BidiClass type) => type is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI;

    private static bool IsNeutral(BidiClass type) =>
        type is BidiClass.B or BidiClass.S or BidiClass.WS or BidiClass.ON
            or BidiClass.FSI or BidiClass.LRI or BidiClass.RLI or BidiClass.PDI;

    private static BidiClass DirectionOf(int level) => (level & 1) == 0 ? BidiClass.L : BidiClass.R;

    // How N0 to N2 see a type: numbers count as right-to-left.
    private static BidiClass? Strong(BidiClass type) => type switch
    {
        BidiClass.L => BidiClass.L,
        BidiClass.R or BidiClass.AN or BidiClass.EN => BidiClass.R,
        _ => null,
    };

    private static int[] MatchIsolates(ReadOnlySpan<BidiClass> classes)
    {
        var match = new int[classes.Length];
        var open = new Stack<int>();
        for (var i = 0; i < classes.Length; i++)
        {
            match[i] = -1;
            if (IsIsolateInitiator(classes[i]))
            {
                open.Push(i);
            }
            else if (classes[i] == BidiClass.PDI && open.TryPop(out var initiator))
            {
                match[i] = initiator;
                match[initiator] = i;
            }
        }

        return match;
    }

    // P2 and P3: the first strong character, skipping the content of isolates.
    private readonly int FirstStrong(int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            switch (_original[i])
            {
                case BidiClass.L:
                    return 0;
                case BidiClass.R or BidiClass.AL:
                    return 1;
                case BidiClass.LRI or BidiClass.RLI or BidiClass.FSI:
                    if (_match[i] < 0)
                    {
                        return 0;
                    }

                    i = _match[i];
                    break;
            }
        }

        return 0;
    }

    // X1 to X8: the levels and overrides of embeddings, overrides and isolates.
    private readonly void ResolveExplicit(int paragraphLevel)
    {
        var stack = new Stack<(int Level, BidiClass? Override, bool Isolate)>();
        stack.Push((paragraphLevel, null, false));
        var overflowIsolates = 0;
        var overflowEmbeddings = 0;
        var validIsolates = 0;
        for (var i = 0; i < _original.Length; i++)
        {
            var type = _original[i];
            var top = stack.Peek();
            _levels[i] = (byte)top.Level;
            switch (type)
            {
                case BidiClass.RLE or BidiClass.LRE or BidiClass.RLO or BidiClass.LRO:
                    {
                        var level = Next(top.Level, type is BidiClass.RLE or BidiClass.RLO);
                        if (level <= MaxDepth && overflowIsolates == 0 && overflowEmbeddings == 0)
                        {
                            BidiClass? forced = type switch { BidiClass.RLO => BidiClass.R, BidiClass.LRO => BidiClass.L, _ => null };
                            stack.Push((level, forced, false));
                        }
                        else if (overflowIsolates == 0)
                        {
                            overflowEmbeddings++;
                        }

                        break;
                    }

                case BidiClass.RLI or BidiClass.LRI or BidiClass.FSI:
                    {
                        _types[i] = top.Override ?? type;
                        var rightToLeft = type == BidiClass.RLI
                            || (type == BidiClass.FSI && FirstStrong(i + 1, _match[i] < 0 ? _original.Length : _match[i]) == 1);
                        var level = Next(top.Level, rightToLeft);
                        if (level <= MaxDepth && overflowIsolates == 0 && overflowEmbeddings == 0)
                        {
                            validIsolates++;
                            stack.Push((level, null, true));
                        }
                        else
                        {
                            overflowIsolates++;
                        }

                        break;
                    }

                case BidiClass.PDI:
                    if (overflowIsolates > 0)
                    {
                        overflowIsolates--;
                    }
                    else if (validIsolates > 0)
                    {
                        overflowEmbeddings = 0;
                        while (!stack.Peek().Isolate)
                        {
                            stack.Pop();
                        }

                        stack.Pop();
                        validIsolates--;
                    }

                    top = stack.Peek();
                    _levels[i] = (byte)top.Level;
                    _types[i] = top.Override ?? type;
                    break;

                case BidiClass.PDF:
                    if (overflowIsolates == 0)
                    {
                        if (overflowEmbeddings > 0)
                        {
                            overflowEmbeddings--;
                        }
                        else if (!top.Isolate && stack.Count >= 2)
                        {
                            stack.Pop();
                        }
                    }

                    break;

                case BidiClass.B:
                    _levels[i] = (byte)paragraphLevel;
                    break;

                case BidiClass.BN:
                    break;

                default:
                    _types[i] = top.Override ?? type;
                    break;
            }
        }

        static int Next(int level, bool rightToLeft) => rightToLeft ? (level + 1) | 1 : (level + 2) & ~1;
    }

    // X10: resolve each isolating run sequence (BD13) on its own.
    private readonly void ResolveSequences(int paragraphLevel)
    {
        // The characters that rule X9 keeps, and where each level run starts among them.
        var kept = new List<int>(_original.Length);
        for (var i = 0; i < _original.Length; i++)
        {
            if (!IsRemoved(_original[i]))
            {
                kept.Add(i);
            }
        }

        var runs = new List<(int Start, int End)>();
        var runAt = new Dictionary<int, int>();
        for (var start = 0; start < kept.Count;)
        {
            var end = start + 1;
            while (end < kept.Count && _levels[kept[end]] == _levels[kept[start]])
            {
                end++;
            }

            runAt.Add(kept[start], runs.Count);
            runs.Add((start, end));
            start = end;
        }

        // The explicit levels decide sos and eos, so take a copy before the implicit rules change them.
        var explicitLevels = _levels.ToArray();
        var sequence = new List<int>();
        foreach (var (start, end) in runs)
        {
            // A run that starts with a matched PDI continues the sequence of its initiator.
            if (_original[kept[start]] == BidiClass.PDI && _match[kept[start]] >= 0)
            {
                continue;
            }

            sequence.Clear();
            var (first, last) = (start, end);
            while (true)
            {
                for (var i = first; i < last; i++)
                {
                    sequence.Add(kept[i]);
                }

                var tail = sequence[^1];
                if (!IsIsolateInitiator(_original[tail]) || _match[tail] < 0 || !runAt.TryGetValue(_match[tail], out var next))
                {
                    break;
                }

                (first, last) = runs[next];
            }

            var level = (int)explicitLevels[sequence[0]];
            var before = start > 0 ? explicitLevels[kept[start - 1]] : paragraphLevel;
            var unmatched = IsIsolateInitiator(_original[sequence[^1]]) && _match[sequence[^1]] < 0;
            var position = kept.BinarySearch(sequence[^1]) + 1;
            var after = !unmatched && position < kept.Count ? explicitLevels[kept[position]] : paragraphLevel;
            var sos = DirectionOf(Math.Max(level, before));
            var eos = DirectionOf(Math.Max(level, after));

            ResolveWeak(sequence, sos);
            ResolveBrackets(sequence, level, sos);
            ResolveNeutrals(sequence, level, sos, eos);
            ResolveImplicit(sequence, level);
        }
    }

    // W1 to W7.
    private readonly void ResolveWeak(List<int> sequence, BidiClass sos)
    {
        var previous = sos;
        foreach (var i in sequence)
        {
            if (_types[i] == BidiClass.NSM)
            {
                _types[i] = IsIsolateInitiator(previous) || previous == BidiClass.PDI ? BidiClass.ON : previous;
            }

            previous = _types[i];
        }

        var strong = sos;
        foreach (var i in sequence)
        {
            switch (_types[i])
            {
                case BidiClass.L or BidiClass.R or BidiClass.AL:
                    strong = _types[i];
                    break;
                case BidiClass.EN when strong == BidiClass.AL:
                    _types[i] = BidiClass.AN;
                    break;
            }
        }

        foreach (var i in sequence)
        {
            if (_types[i] == BidiClass.AL)
            {
                _types[i] = BidiClass.R;
            }
        }

        for (var k = 1; k < sequence.Count - 1; k++)
        {
            var type = _types[sequence[k]];
            var left = _types[sequence[k - 1]];
            if (left == _types[sequence[k + 1]]
                && ((type == BidiClass.ES && left == BidiClass.EN) || (type == BidiClass.CS && left is BidiClass.EN or BidiClass.AN)))
            {
                _types[sequence[k]] = left;
            }
        }

        for (var k = 0; k < sequence.Count;)
        {
            if (_types[sequence[k]] != BidiClass.ET)
            {
                k++;
                continue;
            }

            var end = k + 1;
            while (end < sequence.Count && _types[sequence[end]] == BidiClass.ET)
            {
                end++;
            }

            if ((k > 0 && _types[sequence[k - 1]] == BidiClass.EN) || (end < sequence.Count && _types[sequence[end]] == BidiClass.EN))
            {
                for (var i = k; i < end; i++)
                {
                    _types[sequence[i]] = BidiClass.EN;
                }
            }

            k = end;
        }

        strong = sos;
        foreach (var i in sequence)
        {
            switch (_types[i])
            {
                case BidiClass.ES or BidiClass.ET or BidiClass.CS:
                    _types[i] = BidiClass.ON;
                    break;
                case BidiClass.L or BidiClass.R:
                    strong = _types[i];
                    break;
                case BidiClass.EN when strong == BidiClass.L:
                    _types[i] = BidiClass.L;
                    break;
            }
        }
    }

    // N0: both brackets of a pair get the same direction.
    private readonly void ResolveBrackets(List<int> sequence, int level, BidiClass sos)
    {
        var pairs = BracketPairs(sequence);
        if (pairs.Count == 0)
        {
            return;
        }

        var embedding = DirectionOf(level);
        var preceding = sos;
        var scanned = 0;
        foreach (var (open, close) in pairs)
        {
            // Pairs come in the order of their opening bracket, so the text before it is scanned only once.
            for (; scanned < open; scanned++)
            {
                preceding = Strong(_types[sequence[scanned]]) ?? preceding;
            }

            var found = false;
            var opposite = false;
            for (var k = open + 1; k < close && !found; k++)
            {
                var strong = Strong(_types[sequence[k]]);
                found = strong == embedding;
                opposite |= strong is not null;
            }

            if (!found && !opposite)
            {
                continue;
            }

            var direction = found ? embedding : preceding != embedding ? preceding : embedding;
            SetBracket(sequence, open, direction);
            SetBracket(sequence, close, direction);
        }
    }

    private readonly void SetBracket(List<int> sequence, int position, BidiClass direction)
    {
        _types[sequence[position]] = direction;
        for (var k = position + 1; k < sequence.Count && _original[sequence[k]] == BidiClass.NSM; k++)
        {
            _types[sequence[k]] = direction;
        }
    }

    // BD16: the positions of bracket pairs, sorted by the opening bracket.
    private readonly List<(int Open, int Close)> BracketPairs(List<int> sequence)
    {
        var pairs = new List<(int Open, int Close)>();
        var open = new List<(int Closing, int Position)>(MaxBrackets);
        for (var k = 0; k < sequence.Count; k++)
        {
            var i = sequence[k];
            if (_types[i] != BidiClass.ON || !BidiBracketTable.TryGet(_codePoints[i], out var paired, out var opens))
            {
                continue;
            }

            if (opens)
            {
                if (open.Count == MaxBrackets)
                {
                    break;
                }

                open.Add((Canonical(paired), k));
                continue;
            }

            var closing = Canonical(_codePoints[i]);
            for (var s = open.Count - 1; s >= 0; s--)
            {
                if (open[s].Closing == closing)
                {
                    pairs.Add((open[s].Position, k));
                    open.RemoveRange(s, open.Count - s);
                    break;
                }
            }
        }

        pairs.Sort();
        return pairs;

        // U+232A is canonically equivalent to U+3009.
        static int Canonical(int codePoint) => codePoint == 0x232A ? 0x3009 : codePoint;
    }

    // N1 and N2: neutrals take the direction of the text around them, or else of the embedding.
    private readonly void ResolveNeutrals(List<int> sequence, int level, BidiClass sos, BidiClass eos)
    {
        var previous = sos;
        for (var k = 0; k < sequence.Count;)
        {
            var type = _types[sequence[k]];
            if (!IsNeutral(type))
            {
                previous = Strong(type) ?? previous;
                k++;
                continue;
            }

            var end = k + 1;
            while (end < sequence.Count && IsNeutral(_types[sequence[end]]))
            {
                end++;
            }

            var next = end < sequence.Count ? Strong(_types[sequence[end]]) ?? eos : eos;
            var direction = previous == next ? previous : DirectionOf(level);
            for (; k < end; k++)
            {
                _types[sequence[k]] = direction;
            }
        }
    }

    // I1 and I2.
    private readonly void ResolveImplicit(List<int> sequence, int level)
    {
        foreach (var i in sequence)
        {
            var raise = (level & 1) == 0
                ? _types[i] switch { BidiClass.R => 1, BidiClass.AN or BidiClass.EN => 2, _ => 0 }
                : _types[i] is BidiClass.L or BidiClass.AN or BidiClass.EN ? 1 : 0;
            _levels[i] = (byte)(level + raise);
        }
    }
}
