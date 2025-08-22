using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MudBlazor.Services;

using Shield.SmartFileProcessor.UIBlazorWpf.Services;
using Microsoft.SemanticKernel;
using Shield.SmartFileProcessor.Infrastructure.AiProviders;
using System.Net.Http;
using Shield.SmartFileProcessor.Core.Contracts;
using Shield.SmartFileProcessor.Core.Services;
using Shield.SmartFileProcessor.Infrastructure.FileParsers;
using Shield.SmartFileProcessor.Infrastructure;
using Shield.SmartFileProcessor.UIBlazorWpf.ViewModels;
using Microsoft.Extensions.Configuration;
using System.IO;


namespace Shield.SmartFileProcessor.UIBlazorWpf;
public static class Startup
{
    public static IServiceProvider? Services { get; private set; }

    public static void Init()
    {
        var host = Host.CreateDefaultBuilder()
                         .ConfigureAppConfiguration((context, config) =>
                         {
                             // Автоматическое обновление конфигурации
                             config.SetBasePath(Directory.GetCurrentDirectory())
                             .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                         })
                       .ConfigureServices(WireupServices)
                       .Build();
        Services = host.Services;
    }

    private static void WireupServices(HostBuilderContext context, IServiceCollection services)
    {
        services.AddWpfBlazorWebView();
        services.AddMudServices();

        services.AddSingleton<IFolderPickerService, WinFolderPickerService>();
        services.AddSingleton<ISaveFilePickerService, WinSaveFilePickerService>();

        services.AddSingleton<IFileParser, ExcelFileParser>();
        services.AddSingleton<IFileParser, WordFileParser>();
        services.AddSingleton<IFileParser, TextFileParser>();
        services.AddSingleton<IFileParser, HtmlFileParser>();
        services.AddSingleton<IFileProcessorService, FileProcessorService>(sp =>
        {
            var parserList = sp.GetServices<IFileParser>();
            return new FileProcessorService(parserList);
        });


        services.AddSingleton<IAiService, SemanticKernelAiService>();

        string BaseAddress = context.Configuration.GetValue<string>("AiBaseAddress") ?? "";

        services.AddSingleton<Kernel>(sp => {
            var builder = Kernel.CreateBuilder()
                .AddOpenAIChatCompletion(
                    modelId: "koboldcpp", // или название модели, обязательно!
                    apiKey: "sk-dummy", // не важен для локальных моделей, просто не пустая строка
                    httpClient: new HttpClient
                    {
                        BaseAddress = new Uri(BaseAddress), // адрес вашего KoboldCpp
                        Timeout = TimeSpan.FromMinutes(15)
                    }
                );
            return builder.Build();
        });

        services.AddSingleton<MainViewModel>();

#if DEBUG
    
#endif
    }
}
