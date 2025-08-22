// SemanticKernelAiService.cs
using Polly;
using Polly.Retry;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

using Shield.SmartFileProcessor.Core.Contracts;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.ComponentModel;
using System.Text;

namespace Shield.SmartFileProcessor.Infrastructure.AiProviders;

public class SemanticKernelAiService : IAiService
{
    private readonly Kernel _kernel;
    private readonly IChatCompletionService _chatService;
    
    private static readonly AsyncRetryPolicy retryPolicy = Policy
    .Handle<Exception>() // Можно сделать более узко, например, HttpRequestException
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)), // Exponential backoff
        onRetry: (exception, timespan, retryCount, context) =>
        {
            // Логирование попыток повторения
        }
    );

    public SemanticKernelAiService(Kernel kernel)
    {
        _kernel = kernel;
        _chatService = _kernel.GetRequiredService<IChatCompletionService>();
    }

    public async Task<string> GenerateAsync(string prompt, CancellationToken cancellationToken = default)
    {
        var executionSettings = GetExSettings();
        return await retryPolicy.ExecuteAsync(async () =>
        {
            //GetChatMessageContentAsync	IChatCompletionService.GetChatMessageContentAsync()	Основной способ для диалоговых задач, поддерживает чат-историю, system-prompt, ролей и управление параметрами чата.
            var result = await _chatService.GetChatMessageContentAsync(
                new ChatHistory(prompt), executionSettings: executionSettings, kernel: _kernel, cancellationToken: cancellationToken
            );
            return result?.Content ?? "";
        });
    }

    public async Task<string> GenerateWithVariablesAsync(string template, Dictionary<string, object> variables)
    {
        var executionSettings = GetExSettings();
        var func = _kernel.CreateFunctionFromPrompt(template, executionSettings: executionSettings);
        var args = new KernelArguments();
        foreach (var kv in variables)
            args[kv.Key] = kv.Value;
        var result = await func.InvokeAsync(_kernel, args);
        return result?.ToString() ?? "";
    }

    // 2. Chat с ролью (system+user)
    public async Task<string> GenerateChatWithRolesAsync(string prompt, string systemMessage, CancellationToken cancellationToken = default)
    {
        var history = new ChatHistory();
        history.AddSystemMessage(systemMessage);
        history.AddUserMessage(prompt);

        var result = await _chatService.GetChatMessageContentAsync(
            history,
            executionSettings: GetExSettings(),
            kernel: _kernel,
            cancellationToken: cancellationToken
        );
        return result?.Content ?? "";
    }

    // 3. Chat с кастомной историей: system, пара user-assistant, снова user
    public async Task<string> GenerateChatWithCustomHistoryAsync(string prompt, CancellationToken cancellationToken = default)
    {
        var history = new ChatHistory();
        history.AddSystemMessage("Ты кратко и строго оценивающий эксперт.");
        history.AddUserMessage("Проанализируйте следующее сообщение...");
        history.AddAssistantMessage("Ожидаю текст для анализа.");
        history.AddUserMessage(prompt);

        var result = await _chatService.GetChatMessageContentAsync(
            history,
            executionSettings: GetExSettings(),
            kernel: _kernel,
            cancellationToken: cancellationToken
        );
        return result?.Content ?? "";
    }

    // 4. KernelFunction (C# plugin, аннотация)
    // Регистрация C# KernelFunction происходит однократно — можно добавить флаг, чтобы не делать это при каждом вызове
    private bool _pluginRegistered = false;
    public async Task<string> GenerateWithKernelFunctionAsync(string input, CancellationToken cancellationToken = default)
    {
        if (!_pluginRegistered)
        {
            _kernel.Plugins.AddFromObject(this, "MyPlugin");
            _pluginRegistered = true;
        }

        var args = new KernelArguments { ["input"] = input };
        var result = await _kernel.InvokeAsync("MyPlugin", nameof(MyKernelPlugin), args, cancellationToken);
        return result?.ToString() ?? "(нет данных)";
    }

    [KernelFunction, Description("Краткая экспертная оценка как текстовой плагин")]
    public string MyKernelPlugin([Description("Анализируемый текст")] string input)
    => $"Отчет по: {input}\n(пример — KernelFunction, C# плагин)!";

    // 6. KernelFunction через prompt (CreateFunctionFromPrompt)
    public async Task<string> GenerateWithPromptFunctionAsync(string input, CancellationToken cancellationToken = default)
    {
        var skFunc = _kernel.CreateFunctionFromPrompt(
            "Дай экспертную мини-оценку для этого текста: {{$input}}",
            executionSettings: GetExSettings()
        );
        var args = new KernelArguments { ["input"] = input };
        var result = await _kernel.InvokeAsync(skFunc, args, cancellationToken);
        return result?.ToString() ?? "*Нет данных*";
    }
    public async Task<string> GenerateWithPromptStreamingAsync(
        string input,
        Action<string> onTextUpdate,   // Новый аргумент
        CancellationToken cancellationToken = default)
    {
        var skFunc = _kernel.CreateFunctionFromPrompt(
            "Прокомментируй: {{$input}}",
            executionSettings: GetExSettings()
        );
        var args = new KernelArguments { ["input"] = input };
        var stream = _kernel.InvokeStreamingAsync(skFunc, args, cancellationToken);

        var result = new StringBuilder();
        await foreach (var token in stream)
        {
            result.Append(token);
            onTextUpdate?.Invoke(result.ToString()); // обновляем промежуточный результат
        }
        return result.ToString();
    }


    public static OpenAIPromptExecutionSettings GetExSettings()
    {
        var executionSettings = new OpenAIPromptExecutionSettings
        {
            // Audio: опции аудио при включенной аудиомодальности
            //Audio = null, // (тип не указан, оставляем null)

            // ChatDeveloperPrompt: системный prompt для разработчика
            //ChatDeveloperPrompt = "Assistant is a large language model.",

            // ChatSystemPrompt: системный prompt для чата
            ChatSystemPrompt = "Assistant is a large language model.",

            // ExtensionData: дополнительные параметры
            ExtensionData = null,

            // FrequencyPenalty: штраф за повторяемость (default 0.0)
            FrequencyPenalty = 0.2,         // Не даёт лишних повторов, но не слишком высокий, чтобы не мешать кратким формулировкам.

            // FunctionChoiceBehavior: поведение при выборе функций
            FunctionChoiceBehavior = null,

            // IsFrozen: признак замороженности настроек
            // Обычно только get, не сетится вручную.

            // Logprobs: возвращать логарифмы вероятностей токенов
            Logprobs = false,

            // MaxTokens: максимальное число токенов (default 16, обычно задается явно)
            MaxTokens = 1024, // В большинстве API default = 16, но почти всегда задается явно!

            // Metadata: пользовательские метаданные
            Metadata = null,

            // Modalities: какие типы вывода использовать (текст, изображение, аудио)
            //Modalities = null,

            // ModelId: id модели (например, gpt-4)
            ModelId = null,


            // PresencePenalty: штраф за повторение темы (default 0)
            PresencePenalty = 0.0,          // Стимулировать новые темы не требуется, задача формальная.

            // ReasoningEffort: уровень "усилий" рассуждения (тип не указан)
            ReasoningEffort = null,

            // ResponseFormat: формат результата (обычно "text", но зависит от модели)
            ResponseFormat = null,


            // Seed: для воспроизводимости (default null)
            Seed = null,

            // ServiceId: id сервиса (например, openai, azure_openai)
            ServiceId = null,

            // StopSequences: последовательности для остановки генерации
            StopSequences = Array.Empty<string>(), // Обычно не требуется, если нет специфических стоп-слов.

            // Store: хранить ли результат для дальнейшего использования
            Store = false,

            // Temperature: уровень креативности (default 1.0)
            Temperature = 0.2,              // 0.1, Минимальная креативность, почти всегда “сухой” анализ.

            // TokenSelectionBiases: смещения вероятности токенов
            TokenSelectionBiases = null,

            // ToolCallBehavior: поведение вызова инструментов/функций
            ToolCallBehavior = null,

            // TopLogprobs: количество самых вероятных токенов с logprobs (default 0)
            TopLogprobs = 0,

            // TopP: разнообразие (default 1.0)
            TopP = 0.6,                     // Стандартизировано, минимизирует “редкие” варианты.

            // User: id пользователя (для мониторинга и детекции злоупотреблений)
            User = null,

            // WebSearchOptions: опции поиска по вебу для обновления знаний
            //WebSearchOptions = null
        };
        return executionSettings;
    }
}
