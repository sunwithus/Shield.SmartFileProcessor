using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Infrastructure.FileParsers;

public class TextFileParser : IFileParser
{
    public FileType SupportedType => FileType.Text;
    public async Task<IEnumerable<string>> ExtractContentsAsync(string filePath/*, int? RowIndex = null*/)
    {
        return await Task.FromResult(new[] { await File.ReadAllTextAsync(filePath) });
    }
}
