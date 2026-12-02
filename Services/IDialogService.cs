using System.Collections.Generic;

namespace SftpViewer.Services
{
    public enum DialogSeverity
    {
        Question,
        Warning
    }

    /// <summary>
    /// Everything the view models need from the UI that is not a binding: message boxes,
    /// file pickers and the input prompt. Safe to call from any thread.
    /// </summary>
    public interface IDialogService
    {
        void ShowError(string message);

        bool Confirm(string title, string message, DialogSeverity severity = DialogSeverity.Question, bool defaultToNo = false);

        /// <summary>Returns the trimmed text, or null if the user cancelled.</summary>
        string? Prompt(string title, string prompt, string defaultValue = "");

        /// <summary>Returns the chosen local files, or null if the user cancelled.</summary>
        IReadOnlyList<string>? PickFilesToUpload();

        /// <summary>Returns the chosen local file name, or null if the user cancelled.</summary>
        string? PickDownloadTarget(string suggestedFileName);
    }
}
