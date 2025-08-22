// Infrastructure/FileParsers/ExcelParser.cs

using ClosedXML.Excel;
using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Infrastructure.FileParsers;

public class ExcelFileParser : IFileParser
{
    public FileType SupportedType => FileType.Excel;
    public async Task<IEnumerable<string>> ExtractContentsAsync(string filePath)
    {
        var result = new List<string>();
        using var workbook = new XLWorkbook(filePath);
        var worksheet = workbook.Worksheets.First();
        var column = worksheet.Column(2);
        foreach (var cell in column.CellsUsed())
            result.Add(cell.GetString());
        return await Task.FromResult(result);
    }
}
