using Shield.SmartFileProcessor.Core.Models;
using Shield.SmartFileProcessor.Core.Services;
using Shield.SmartFileProcessor.Core.Contracts;
using System.Collections.Concurrent;
using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Infrastructure;

public class FileProcessorService : IFileProcessorService
{
    private readonly IEnumerable<IFileParser> _parsers;

    public FileProcessorService(IEnumerable<IFileParser> parsers)
    {
        _parsers = parsers;
    }


    public async Task<Dictionary<string, string>> ProcessFilesAsync(
        IEnumerable<FileProcessRequest> files,
        IAiService aiService,
        Action<string>? onProgress = null,
        Action<string, string>? onResult = null,
        CancellationToken cancellationToken = default)
    {
        var results = new ConcurrentDictionary<string, string>();
        var tasks = new List<Task>();

        foreach (var fileReq in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var parser = _parsers.FirstOrDefault(p => p.SupportedType == DetermineFileType(fileReq.FilePath));
            if (parser == null) continue;

            var contentItems = await parser.ExtractContentsAsync(fileReq.FilePath);
            var fileType = DetermineFileType(fileReq.FilePath);

            if (fileType == FileType.Excel)
            {
                int rowIndex = 1;
                foreach (var fragment in contentItems)
                {
                    if (string.IsNullOrWhiteSpace(fragment)) { rowIndex++; continue;}

                    var prompt = fileReq.Prompt.Contains("{{content}}")
                        ? fileReq.Prompt.Replace("{{content}}", fragment)
                        : $"{fileReq.Prompt}\n---\n{fragment} \\no_think";

                    // Ключ для сохранения
                    string key = $"{Path.GetFileName(fileReq.FilePath)} (строка {rowIndex})";

                    onProgress?.Invoke($"Excel: {Path.GetFileName(fileReq.FilePath)}, строка {rowIndex}");

                    var answer = await aiService.GenerateAsync(prompt, cancellationToken);

                    onResult?.Invoke(key, answer.Replace("<think>", "").Replace("</think>", "").Trim());
                    results[key] = answer.Replace("<think>", "").Replace("</think>", "").Trim();

                    rowIndex++;
                }
            }
            else
            {
                // Старый путь для других типов файлов: цельный текст всего файла
                var content = string.Join("\n", contentItems);
                if (string.IsNullOrWhiteSpace(content)) continue;

                string promptText = fileReq.Prompt.Contains("{{content}}")
                    ? fileReq.Prompt.Replace("{{content}}", content)
                    : $"{fileReq.Prompt}\n---\n{content} \\no_think";

                var answer = await aiService.GenerateAsync(promptText, cancellationToken);
                results[fileReq.FilePath] =
                    answer.Replace("<think>", "").Replace("</think>", "").Trim();
            }
        }

        await Task.WhenAll(tasks);
        return results.ToDictionary(x => x.Key, x => x.Value);
    }


    private static SmartFileProcessor.Core.Enums.FileType DetermineFileType(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLower();
        return ext switch
        {
            ".xlsx" or ".xls" => SmartFileProcessor.Core.Enums.FileType.Excel,
            ".docx" or ".doc" => SmartFileProcessor.Core.Enums.FileType.Word,
            ".txt" => SmartFileProcessor.Core.Enums.FileType.Text,
            ".html" or ".htm" => SmartFileProcessor.Core.Enums.FileType.Html,
            _ => SmartFileProcessor.Core.Enums.FileType.Unsupported
        };
    }
}
