using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using SftpViewer.Dialogs;
using SftpViewer.ViewModels;

namespace SftpViewer.Services
{
    public class DialogService : IDialogService
    {
        private const string Caption = "SFTP Viewer";

        public void ShowError(string message)
        {
            OnUiThread(() =>
            {
                Show(message, Caption, MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK);
                return true;
            });
        }

        public bool Confirm(string title, string message, DialogSeverity severity = DialogSeverity.Question, bool defaultToNo = false)
        {
            return OnUiThread(() =>
            {
                var icon = severity == DialogSeverity.Warning ? MessageBoxImage.Warning : MessageBoxImage.Question;
                var defaultResult = defaultToNo ? MessageBoxResult.No : MessageBoxResult.Yes;

                return Show(message, title, MessageBoxButton.YesNo, icon, defaultResult) == MessageBoxResult.Yes;
            });
        }

        public string? Prompt(string title, string prompt, string defaultValue = "")
        {
            return OnUiThread(() =>
            {
                var viewModel = new InputDialogViewModel(title, prompt, defaultValue);
                var dialog = new InputDialog { DataContext = viewModel, Owner = Owner };

                return dialog.ShowDialog() == true ? viewModel.Value : null;
            });
        }

        public IReadOnlyList<string>? PickFilesToUpload()
        {
            return OnUiThread(() =>
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Upload files",
                    Multiselect = true,
                    Filter = "All files (*.*)|*.*"
                };

                return Show(dialog) ? dialog.FileNames : null;
            });
        }

        public string? PickDownloadTarget(string suggestedFileName)
        {
            return OnUiThread(() =>
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Download file",
                    FileName = suggestedFileName,
                    Filter = "All files (*.*)|*.*"
                };

                return Show(dialog) ? dialog.FileName : null;
            });
        }

        private static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage icon, MessageBoxResult defaultResult)
        {
            var owner = Owner;

            return owner == null
                ? MessageBox.Show(message, title, buttons, icon, defaultResult)
                : MessageBox.Show(owner, message, title, buttons, icon, defaultResult);
        }

        private static bool Show(CommonDialog dialog)
        {
            var owner = Owner;

            return (owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true;
        }

        private static Window? Owner
        {
            get
            {
                var application = Application.Current;
                return application?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? application?.MainWindow;
            }
        }

        private static T OnUiThread<T>(Func<T> action)
        {
            var dispatcher = Application.Current.Dispatcher;

            return dispatcher.CheckAccess() ? action() : dispatcher.Invoke(action);
        }
    }
}
