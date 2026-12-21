namespace NetReporter.Pdf;

/// <summary>
/// Puts the dates of the document information dictionary in UTC. SkiaSharp (<c>SKTimeDateTimeInternal.Create</c>)
/// writes the wall clock it is given with an offset computed as the host's local hour minus the UTC hour, with no wrap
/// at midnight and no minutes: Tokyo at midnight comes out as <c>-15'00'</c>, Honduras on an unspecified date as
/// <c>+12'00'</c>. The renderer hands it the instant in UTC, so the right offset is always <c>+00'00'</c>: same length as
/// the one written, so no byte moves and the cross-reference table stays valid.
/// </summary>
internal static class PdfDates
{
    private static ReadOnlySpan<byte> Creation => "/CreationDate (D:"u8;
    private static ReadOnlySpan<byte> Modified => "/ModDate (D:"u8;
    private static ReadOnlySpan<byte> Utc => "+00'00'"u8;

    // D:YYYYMMDDHHmmSS then the offset: sign, two digits, apostrophe, two digits, apostrophe.
    private const int Digits = 14;
    private const int OffsetLength = 7;

    public static void WriteUtcOffsets(Span<byte> pdf)
    {
        WriteUtcOffset(pdf, Creation);
        WriteUtcOffset(pdf, Modified);
    }

    private static void WriteUtcOffset(Span<byte> pdf, ReadOnlySpan<byte> key)
    {
        var at = pdf.IndexOf(key);
        if (at < 0)
        {
            return;
        }

        var offset = pdf.Slice(at + key.Length + Digits);
        if (offset.Length > OffsetLength && IsOffset(offset[..OffsetLength]) && offset[OffsetLength] == (byte)')')
        {
            Utc.CopyTo(offset);
        }
    }

    private static bool IsOffset(ReadOnlySpan<byte> s) =>
        s[0] is (byte)'+' or (byte)'-' && char.IsAsciiDigit((char)s[1]) && char.IsAsciiDigit((char)s[2]) && s[3] == (byte)'\''
        && char.IsAsciiDigit((char)s[4]) && char.IsAsciiDigit((char)s[5]) && s[6] == (byte)'\'';
}
