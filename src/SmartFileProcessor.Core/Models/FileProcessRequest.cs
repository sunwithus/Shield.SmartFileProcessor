namespace Shield.SmartFileProcessor.Core.Models;

public class FileProcessRequest
{
    public string FilePath { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    //public int? RowIndex { get; set; }

}
