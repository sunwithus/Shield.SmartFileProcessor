using Xceed.Words.NET;
using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Infrastructure.FileParsers;

public class WordFileParser : IFileParser
{
    public FileType SupportedType => FileType.Word;
    public async Task<IEnumerable<string>> ExtractContentsAsync(string filePath/*, int? RowIndex = null*/)
    {
        using var doc = DocX.Load(filePath);
        return await Task.FromResult(new[] { doc.Text });
    }
}
