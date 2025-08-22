// Core/Contracts/IFileParser.cs

using Shield.SmartFileProcessor.Core.Enums;

namespace Shield.SmartFileProcessor.Core.Contracts;
public interface IFileParser
{
    FileType SupportedType { get; }
    Task<IEnumerable<string>> ExtractContentsAsync(string filePath/*, int? RowIndex = null*/);
}
