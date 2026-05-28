namespace WebSol.Features.IngestData.Helpers;

public static class FileParser
{
    public static IEnumerable<string> ParseCsv(Stream stream)
    {
        using var reader = new StreamReader(stream);
        while (!reader.EndOfStream)
        {
            yield return reader.ReadLine() ?? string.Empty;
        }
    }
}