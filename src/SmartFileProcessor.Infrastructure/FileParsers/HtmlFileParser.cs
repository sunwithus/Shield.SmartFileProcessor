using HtmlAgilityPack;

using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Infrastructure.FileParsers;

public class HtmlFileParser : IFileParser
{
    public FileType SupportedType => FileType.Html;
    public async Task<IEnumerable<string>> ExtractContentsAsync(string filePath/*, int? RowIndex = null*/)
    {
        var doc = new HtmlDocument();
        doc.Load(filePath);
        // Только текстовое содержимое
        var text = doc.DocumentNode.InnerText;
        return await Task.FromResult(new[] { text });
    }
}
