namespace SmartPdf.Barcodes;

/// <summary>How much of a QR code can be damaged or covered and still be read.</summary>
public enum QrErrorCorrection
{
    /// <summary>About 7 % of the codewords can be restored.</summary>
    L,

    /// <summary>About 15 % of the codewords can be restored.</summary>
    M,

    /// <summary>About 25 % of the codewords can be restored.</summary>
    Q,

    /// <summary>About 30 % of the codewords can be restored.</summary>
    H,
}
