using Microsoft.Win32;

namespace Shield.SmartFileProcessor.UIBlazorWpf.Services;

public interface ISaveFilePickerService
{
    Task<string?> PickSaveFilePathAsync(string suggestedFileName, string filters);
}

public class WinSaveFilePickerService : ISaveFilePickerService
{
    public Task<string?> PickSaveFilePathAsync(string suggestedFileName, string filters)
    {
        var dlg = new SaveFileDialog
        {
            FileName = suggestedFileName,
            Filter = filters,
            DefaultExt = ".xlsx",
        };
        try
        {
            var result = dlg.ShowDialog();
            return Task.FromResult(result == true ? dlg.FileName : null);
        }
        catch (System.Runtime.InteropServices.SEHException)
        {
            return Task.FromResult<string?>(null);
        }
    }
}
