using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Models;


namespace Shield.SmartFileProcessor.Core.Services;

public interface IFileProcessorService
{
    Task<Dictionary<string, string>> ProcessFilesAsync(
        IEnumerable<FileProcessRequest> files,
        IAiService aiService,
        Action<string>? onProgress = null,
        Action<string, string>? onResult = null,
        CancellationToken cancellationToken = default);
}
