namespace SmartPdf.Barcodes;

/// <summary>Collects the bits of the data codewords, most significant bit first.</summary>
internal sealed class QrBitStream(int capacity)
{
    private readonly byte[] _codewords = new byte[capacity];
    private int _length;

    internal void Append(int value, int bits)
    {
        for (var bit = bits - 1; bit >= 0; bit--, _length++)
        {
            _codewords[_length / 8] |= (byte)(((value >> bit) & 1) << (7 - (_length % 8)));
        }
    }

    /// <summary>Adds the terminator and the padding and returns the data codewords.</summary>
    internal byte[] Finish()
    {
        // The terminator and the bits up to the next byte are zeros, which the array already holds.
        _length = Math.Min(_length + 4, _codewords.Length * 8);
        for (int i = (_length + 7) / 8, pad = 0xEC; i < _codewords.Length; i++, pad ^= 0xEC ^ 0x11)
        {
            _codewords[i] = (byte)pad;
        }

        return _codewords;
    }
}
