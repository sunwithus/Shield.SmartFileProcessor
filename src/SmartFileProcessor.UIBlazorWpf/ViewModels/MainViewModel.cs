using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shield.SmartFileProcessor.Core.Services;
using Shield.SmartFileProcessor.Core.Models;
using Shield.SmartFileProcessor.Core.Contracts;
using System.Collections.ObjectModel;
using Shield.SmartFileProcessor.UIBlazorWpf.Services;
using System.IO;
using ClosedXML.Excel;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;

namespace Shield.SmartFileProcessor.UIBlazorWpf.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IConfiguration _configuration;
    private CancellationTokenSource? _cts;

    private readonly IFileProcessorService _fileProcessorService;
    private readonly IAiService _aiService;
    private readonly IFolderPickerService _folderPicker;
    private readonly ISaveFilePickerService _saveFilePicker;

    [ObservableProperty]
    private string selectedFolder;

    [ObservableProperty]
    private string prompt;
    [ObservableProperty]
    private ObservableCollection<string> selectedFiles = new();
    [ObservableProperty]
    private ObservableCollection<(string File, string Result)> results = new();

    [ObservableProperty]
    private int progressPercent;

    [ObservableProperty]
    private bool isProcessing;

    public string StartStopButtonText => IsProcessing ? "Стоп" : "Старт";

    [ObservableProperty]
    private string? statusMessage;


    [ObservableProperty]
    private bool useVariablesMethod; // true = GenerateWithVariablesAsync

    public string[] AiMethods => new[] { "GenerateAsync", "GenerateWithVariablesAsync" };

    [ObservableProperty]
    private string selectedAiMethod = "GenerateAsync";

    public Action? StateHasChangedAction { get; set; }

    partial void OnIsProcessingChanged(bool value)
    {
        // событие MVVM Toolkit
        OnPropertyChanged(nameof(StartStopButtonText));
    }

    public MainViewModel(IFileProcessorService fileProcessorService, IAiService aiService, IFolderPickerService folderPicker, ISaveFilePickerService saveFilePicker, IConfiguration configuration)
    {
        _fileProcessorService = fileProcessorService;
        _aiService = aiService;
        _folderPicker = folderPicker;
        _saveFilePicker = saveFilePicker;
        _configuration = configuration;

        Prompt = _configuration["SavedPrompt"] ?? string.Empty;
    }

    [RelayCommand]
    public async Task SaveResultsWithPickerAsync()
    {
        var pickedPath = await _saveFilePicker.PickSaveFilePathAsync("Результат.xlsx", "Excel Files (*.xlsx)|*.xlsx|All Files (*.*)|*.*");
        if (!string.IsNullOrEmpty(pickedPath))
        {
            await SaveResultsToExcelAsync(pickedPath);
        }
    }

    [RelayCommand]
    public async Task StartOrStopProcessingAsync()
    {
        if (!IsProcessing)
        {
            // стартуем процесс
            _cts = new CancellationTokenSource();
            await ProcessFilesAsync(_cts.Token);
        }
        else
        {
            // останавливаем
            _cts?.Cancel();
        }
    }

    [RelayCommand]
    public async Task PickFolderAndLoadFilesAsync()
    {
        try
        {
            var folder = await _folderPicker.PickFolderAsync();
            if (string.IsNullOrWhiteSpace(folder)) return;

            selectedFolder = folder;
            // Собираем все файлы нужных типов
            var files = Directory.GetFiles(folder, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => new[] { ".xlsx", ".xls", ".doc", ".docx", ".txt", ".html", ".htm" }.Contains(Path.GetExtension(f).ToLower()));
            SelectedFiles.Clear();
            foreach (var f in files)
                SelectedFiles.Add(f);
        }
        catch (Exception ex)
        {
            statusMessage = ex.Message; 
        }

    }

    [RelayCommand]
    public async Task ProcessFilesAsync(CancellationToken token)
    {
        SavePromptToAppSettings();
        _autoSaveCounter = 0;
        try
        {
            IsProcessing = true;
            StatusMessage = "Обработка файлов...";
            ProgressPercent = 0;
            Results.Clear();

            var requests = SelectedFiles.Select(f => new FileProcessRequest { FilePath = f, Prompt = Prompt }).ToList();
            int total = await GetTotalTaskCountAsync(requests);
            int processed = 0;
            StatusMessage += $"\nВсего файлов: {requests.Count}.\nExcel строк: {total - requests.Count}\n";

            foreach (var fileReq in requests)
            {
                token.ThrowIfCancellationRequested();

                var ext = Path.GetExtension(fileReq.FilePath).ToLower();
                if (ext == ".xlsx" || ext == ".xls")
                {
                    try
                    {
                        var resultDict = await _fileProcessorService.ProcessFilesAsync(new[] { fileReq }, _aiService,
                            progress =>
                            {
                                processed++;
                                _autoSaveCounter++;
                                StatusMessage += $"В обработке: ({processed}/{total}) {progress}\n";
                                ProgressPercent = total > 0 ? (processed * 100) / total : 100;
                                StateHasChangedAction?.Invoke();
                            },
                                (key, value) => {
                                    Results.Add((key, value));
                                    StateHasChangedAction?.Invoke();
                                    if (_autoSaveCounter % 5 == 0) _ = SaveResultsToExcelAsync();
                                },
                            token
                        );
                    }
                    catch (OperationCanceledException)
                    {
                        Results.Add((Path.GetFileName(fileReq.FilePath), "Остановка по запросу пользователя"));
                        break;
                    }
                    catch (Exception ex)
                    {
                        Results.Add((Path.GetFileName(fileReq.FilePath), $"Ошибка: {ex.Message}"));
                    }
                }
                else
                {
                    processed++;
                    _autoSaveCounter++;
                    StatusMessage += $"В обработке ({processed}/{total}): {Path.GetFileName(fileReq.FilePath)}";
                    StateHasChangedAction?.Invoke();
                    await Task.Delay(5);
                    ProgressPercent = total > 0 ? (processed * 100) / total : 100;

                    try
                    {
                        var resultDict = await _fileProcessorService.ProcessFilesAsync(new[] { fileReq }, _aiService);
                        foreach (var kv in resultDict)
                        {
                            Results.Add((Path.GetFileName(kv.Key), kv.Value));
                            if (_autoSaveCounter % 5 == 0)
                                await SaveResultsToExcelAsync();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        Results.Add((fileReq.FilePath, "Остановка по запросу пользователя"));
                        break;
                    }
                    catch (Exception ex)
                    {
                        Results.Add((fileReq.FilePath, $"Ошибка: {ex.Message}"));
                    }

                }
            }
            // --- Финальное автосохранение по завершении всех задач
            await SaveResultsToExcelAsync();
            StatusMessage += "\nГотово";
        }
        catch (OperationCanceledException)
        {
            StatusMessage += "\nОстановлено пользователем.";
            await SaveResultsToExcelAsync();
        }
        catch (Exception ex)
        {
            StatusMessage += "Ошибка " + ex.Message;
            await SaveResultsToExcelAsync();
        }
        finally
        {
            IsProcessing = false;
            StateHasChangedAction?.Invoke();
        }
    }


    [RelayCommand]
    public async Task SaveResultsToExcelAsync()
    {
        // Проверка: выбрана ли папка
        if (string.IsNullOrWhiteSpace(selectedFolder))
            return;

        // Путь к файлу
        string filePath = Path.Combine(selectedFolder, "РЕЗУЛЬТАТ", "Результат.xlsx");

        
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Results");

        ws.Cell(1, 1).Value = "Файл";
        ws.Cell(1, 2).Value = "Ответ";

        int row = 2;
        foreach (var item in Results)
        {
            ws.Cell(row, 1).Value = item.File;
            ws.Cell(row, 2).Value = item.Result;
            row++;
        }
        workbook.SaveAs(filePath);
    }

    private int _autoSaveCounter = 0;

    private string GetAutoSavePath()
    {
        if (string.IsNullOrWhiteSpace(selectedFolder))
            return Path.Combine(Directory.GetCurrentDirectory(), "РЕЗУЛЬТАТ", "Результат.xlsx");
        return Path.Combine(selectedFolder, "РЕЗУЛЬТАТ", "Результат.xlsx");
    }

    public async Task SaveResultsToExcelAsync(string? userFilePath = null)
    {
        var filePath = userFilePath;
        if (string.IsNullOrEmpty(filePath))
            filePath = GetAutoSavePath();

        var dir = Path.GetDirectoryName(filePath);
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Results");

        ws.Cell(1, 1).Value = "Файл";
        ws.Cell(1, 2).Value = "Оценка";
        ws.Cell(1, 3).Value = "Ответ";

        int row = 2;
        foreach (var item in Results)
        {
            ws.Cell(row, 1).Value = item.File;
            ws.Cell(row, 2).Value = GetDangerLevel(item.Result);
            ws.Cell(row, 3).Value = item.Result;
            row++;
        }
        workbook.SaveAs(filePath);
    }

    public void SavePromptToAppSettings()
    {
        var jsonPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
        dynamic json = Newtonsoft.Json.JsonConvert.DeserializeObject(File.ReadAllText(jsonPath));
        json["SavedPrompt"] = Prompt;
        File.WriteAllText(jsonPath, Newtonsoft.Json.JsonConvert.SerializeObject(json, Newtonsoft.Json.Formatting.Indented));
    }
    private async Task<int> GetTotalTaskCountAsync(IEnumerable<FileProcessRequest> requests)
    {
        int total = 0;
        foreach (var fileReq in requests)
        {
            var ext = Path.GetExtension(fileReq.FilePath).ToLower();
            if (ext == ".xlsx" || ext == ".xls")
            {
                // Получаем количество строк столбца 2, как при ExtractContentsAsync
                using var workbook = new XLWorkbook(fileReq.FilePath);
                var worksheet = workbook.Worksheets.First();
                var lastRow = worksheet.LastRowUsed().RowNumber();
                for (int row = 1; row <= lastRow; row++)
                {
                    var value = worksheet.Cell(row, 2).GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                        total++;
                }
            }
            else
            {
                total++;
            }
        }
        return total;
    }

    // Метод возвращает уровень опасности на основе первой строки входной строки.
    // Если в первой строке найдено число от 1 до 99, оно возвращается как строка.
    // Иначе возвращается "unknown".
    public static string? GetDangerLevel(string input)
    {
        // Создаем регулярное выражение для поиска числа от 1 до 99.
        // \b - граница слова (предотвращает совпадение с числами длиннее двух знаков).
        // \d{1,2} - одно или два цифры (от 0 до 99).
        Regex regex = new Regex(@"\b\d{1,2}\b");

        // Обрезаем лишние пробелы и делим строку по символам новой строки.
        // Берем первую строку из массива.
        Match match = regex.Match(input.Trim().Split('\n')[0]);

        // Если найдено совпадение, возвращаем его значение.
        // Иначе возвращаем "unknown".
        return match.Success ? match.Value : "unknown";
    }
}
