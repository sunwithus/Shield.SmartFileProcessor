// WindowsFolderPicker.cs

using Ookii.Dialogs.Wpf;
using WinForms = System.Windows.Forms;

namespace Shield.SmartFileProcessor.UIBlazorWpf.Services;

public interface IFolderPickerService
{
    Task<string> PickFolderAsync(string description = "Выберите папку", string rootDir = null);
}
public class WinFolderPickerService : IFolderPickerService
{
    public Task<string> PickFolderAsync(string description, string rootDir)
    {
        var tcs = new TaskCompletionSource<string>();
        try
        {
            /*
            var dialog = new VistaFolderBrowserDialog
            {
                Description = description,
                SelectedPath = rootDir
            };

            if (dialog.ShowDialog() == true)
            {
                tcs.SetResult(dialog.SelectedPath);
            }
            else
            {
                tcs.SetResult(null);
            }
            */
            var dialog = new WinForms.FolderBrowserDialog
            {
                Description = description ?? "Выберите папку",
                SelectedPath = rootDir,
                ShowNewFolderButton = true
            };

            // STA-thread гарантирован в обычном WPF-приложении

            var result = dialog.ShowDialog();
            if (result == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                tcs.SetResult(dialog.SelectedPath);
            }
            else
            {
                tcs.SetResult(null);
            }
        }
        catch (System.Runtime.InteropServices.SEHException ex)
        {
            tcs.SetException(new Exception("Ошибка Windows при выборе папки. Обновите Windows и попробуйте снова.", ex));
        }
        catch (Exception ex)
        {
            tcs.SetException(ex);
        }
        return tcs.Task;
    }
}
