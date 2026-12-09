internal static class PortfolioImageContent
{
    public static string? DetectType(ReadOnlySpan<byte> content)
    {
        if (content.Length < 12)
            return null;
        if (content.StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            return "image/jpeg";
        if (content.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return "image/png";
        if (content.StartsWith("RIFF"u8) && content[8..].StartsWith("WEBP"u8))
            return "image/webp";
        return null;
    }
}
