using System.Threading;

using Shield.SmartFileProcessor.Core.Models;

namespace Shield.SmartFileProcessor.Core.Contracts;

public interface IAiService
{
    Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken = default);
    Task<string> GenerateWithVariablesAsync(string template, Dictionary<string, object> variables);
    Task<string> GenerateChatWithRolesAsync(string prompt, string systemMessage, CancellationToken cancellationToken = default);
    Task<string> GenerateChatWithCustomHistoryAsync(string prompt, CancellationToken cancellationToken = default);
    Task<string> GenerateWithKernelFunctionAsync(string input, CancellationToken cancellationToken = default);
    Task<string> GenerateWithPromptFunctionAsync(string input, CancellationToken cancellationToken = default);
    Task<string> GenerateWithPromptStreamingAsync(string input, Action<string> onTextUpdate, CancellationToken cancellationToken = default);
}
