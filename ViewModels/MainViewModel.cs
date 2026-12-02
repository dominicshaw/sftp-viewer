using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Renci.SshNet.Common;
using SftpViewer.Models;
using SftpViewer.MVVM;
using SftpViewer.Services;

namespace SftpViewer.ViewModels
{
    public class MainViewModel : ViewModelBase, IDisposable
    {
        #region " background variables "
        private IReadOnlyList<RemoteFileItem> _items = Array.Empty<RemoteFileItem>();
        private RemoteFileItem? _selectedItem;
        private string _pathText = "";
        #endregion

        private readonly ISftpService _sftp;
        private readonly IDialogService _dialogs;
        private readonly NavigationHistory _history;

        private CancellationTokenSource? _operation;
        private bool _navigatingHistory;
        private bool _disposed;

        public MainViewModel(ISftpService sftp, IDialogService dialogs, ConnectionViewModel connection, StatusViewModel status, NavigationHistory history)
        {
            _sftp = sftp;
            _dialogs = dialogs;
            _history = history;

            Connection = connection;
            Status = status;

            _sftp.ConfirmHostKey = ConfirmHostKey;

            ConnectCommand = new AsyncCommand(ConnectOrDisconnectAsync, () => !Status.IsBusy);
            BackCommand = new AsyncCommand(() => GoHistoryAsync(-1), () => CanInteract && _history.CanGoBack);
            ForwardCommand = new AsyncCommand(() => GoHistoryAsync(1), () => CanInteract && _history.CanGoForward);
            UpCommand = new AsyncCommand(GoUpAsync, () => CanInteract);
            HomeCommand = new AsyncCommand(GoHomeAsync, () => CanInteract);
            RefreshCommand = new AsyncCommand(RefreshAsync, () => CanInteract);
            GoCommand = new AsyncCommand(GoToEnteredPathAsync, () => CanInteract);
            NavigateToCommand = new AsyncCommand<string>(NavigateToAsync, path => CanInteract);
            OpenCommand = new AsyncCommand(() => OpenSelectedAsync(downloadFiles: false), () => CanInteract && SelectedItem is { IsNavigable: true });
            ActivateCommand = new AsyncCommand<RemoteFileItem?>(ActivateAsync, item => CanInteract);
            UploadCommand = new AsyncCommand(UploadAsync, () => CanInteract);
            DropFilesCommand = new AsyncCommand<string[]>(DropFilesAsync, paths => CanInteract && paths != null);
            DownloadCommand = new AsyncCommand(DownloadSelectedAsync, () => CanInteract && SelectedItem is { IsParentEntry: false, IsDirectory: false });
            NewFolderCommand = new AsyncCommand(CreateFolderAsync, () => CanInteract);
            RenameCommand = new AsyncCommand(RenameSelectedAsync, () => CanInteract && HasSelection);
            DeleteCommand = new AsyncCommand(DeleteSelectedAsync, () => CanInteract && HasSelection);
            CancelCommand = new DelegateCommand(() => _operation?.Cancel(), () => Status.CanCancel);
            WindowClosingCommand = new DelegateCommand<CancelEventArgs>(OnWindowClosing);
            WindowClosedCommand = new DelegateCommand(Dispose);
        }

        #region " child view models "
        public ConnectionViewModel Connection { get; }
        public StatusViewModel Status { get; }
        #endregion

        #region " commands "
        public ICommand ConnectCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand ForwardCommand { get; }
        public ICommand UpCommand { get; }
        public ICommand HomeCommand { get; }
        public ICommand RefreshCommand { get; }
        public ICommand GoCommand { get; }
        public ICommand NavigateToCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand ActivateCommand { get; }
        public ICommand UploadCommand { get; }
        public ICommand DropFilesCommand { get; }
        public ICommand DownloadCommand { get; }
        public ICommand NewFolderCommand { get; }
        public ICommand RenameCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand WindowClosingCommand { get; }
        public ICommand WindowClosedCommand { get; }
        #endregion

        #region " bound state "
        public ObservableCollection<BreadcrumbItem> Breadcrumbs { get; } = new();

        public IReadOnlyList<RemoteFileItem> Items
        {
            get { return _items; }
            private set
            {
                _items = value;
                OnPropertyChanged();
            }
        }

        public RemoteFileItem? SelectedItem
        {
            get { return _selectedItem; }
            set
            {
                if (Equals(value, _selectedItem)) return;
                _selectedItem = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OpenMenuHeader));
                OnPropertyChanged(nameof(DeleteMenuHeader));
                OnPropertyChanged(nameof(DeleteButtonText));
                OnPropertyChanged(nameof(DeleteToolTip));
            }
        }

        public string PathText
        {
            get { return _pathText; }
            set
            {
                if (value == _pathText) return;
                _pathText = value;
                OnPropertyChanged();
            }
        }

        public bool IsConnected => _sftp.IsConnected;

        /// <summary>Connected and not in the middle of an operation.</summary>
        public bool CanInteract => _sftp.IsConnected && !Status.IsBusy;

        public string Title => IsConnected && !string.IsNullOrWhiteSpace(_sftp.Host)
            ? $"SFTP Viewer – {_sftp.Username}@{_sftp.Host}:{_sftp.Port}"
            : "SFTP Viewer";

        public string OpenMenuHeader => SelectedItem switch
        {
            { IsParentEntry: true } => "Open parent folder",
            { IsDirectory: true } => "Open folder",
            _ => "Open"
        };

        public string DeleteMenuHeader => SelectedItem switch
        {
            { IsSymbolicLink: true } => "Delete link…",
            { IsDirectory: true } => "Delete folder…",
            _ => "Delete…"
        };

        public string DeleteButtonText => SelectedItem is { IsDirectory: true, IsSymbolicLink: false }
            ? "Delete folder"
            : "Delete";

        public string DeleteToolTip => SelectedItem switch
        {
            { IsSymbolicLink: true } => "Delete the selected link (the target is left alone)",
            { IsDirectory: true } => "Delete the selected folder and everything inside it",
            { } => "Delete the selected file",
            _ => "Delete the selected file or folder"
        };

        private bool HasSelection => SelectedItem is { IsParentEntry: false };
        #endregion

        #region " connect / disconnect "
        private async Task ConnectOrDisconnectAsync()
        {
            if (Status.IsBusy)
                return;

            if (_sftp.IsConnected)
            {
                await DisconnectAsync();
                return;
            }

            var details = Connection.Validate(out var validationError, out var invalidField);
            if (details == null)
            {
                ShowError(validationError);
                if (invalidField.HasValue)
                    Connection.Focus(invalidField.Value);
                return;
            }

            await RunBusyAsync("Connecting…", async _ =>
            {
                try
                {
                    await _sftp.ConnectAsync(details.Host, details.Port, details.Username, details.Password);
                    await LoadDirectoryAsync(_sftp.HomePath, "Connected.");
                }
                catch (SshAuthenticationException ex)
                {
                    ShowError("Authentication failed. Check the username and password.", ex);
                }
                catch (SshConnectionException ex)
                {
                    ShowError(ex.Message.Contains("trust", StringComparison.OrdinalIgnoreCase)
                        ? "Connection cancelled: the host key was not trusted."
                        : "Could not connect to the server.", ex);
                }
                catch (Exception ex)
                {
                    ShowError("Could not connect to the server.", ex);
                }
            });
        }

        private async Task DisconnectAsync()
        {
            await RunBusyAsync("Disconnecting…", async _ =>
            {
                await _sftp.DisconnectAsync();

                Items = Array.Empty<RemoteFileItem>();
                PathText = "";
                Status.ItemCountText = "";
                _history.Clear();
                Breadcrumbs.Clear();
                Status.SetMessage("Disconnected.");
            });
        }

        private bool ConfirmHostKey(string host, string fingerprint, string keyType)
        {
            var message =
                $"The host key for '{host}' has not been verified before.\n\n" +
                $"Key type: {keyType}\n" +
                $"SHA-256 fingerprint:\n{fingerprint}\n\n" +
                "Do you trust this host and want to continue connecting?";

            return _dialogs.Confirm("Verify host key", message, DialogSeverity.Warning, defaultToNo: true);
        }
        #endregion

        #region " navigation "
        private async Task GoUpAsync()
        {
            if (!_sftp.IsConnected)
                return;

            await LoadDirectoryAsync(RemotePath.GetParentPath(_sftp.CurrentPath));
        }

        private async Task GoHomeAsync()
        {
            if (!_sftp.IsConnected)
                return;

            await LoadDirectoryAsync(_sftp.HomePath);
        }

        private async Task RefreshAsync()
        {
            if (!_sftp.IsConnected)
                return;

            await LoadDirectoryAsync(_sftp.CurrentPath);
        }

        private async Task GoToEnteredPathAsync()
        {
            if (!_sftp.IsConnected)
                return;

            await LoadDirectoryAsync(RemotePath.NormalisePath(PathText));
        }

        private async Task NavigateToAsync(string path)
        {
            if (CanInteract)
                await LoadDirectoryAsync(path);
        }

        private async Task GoHistoryAsync(int delta)
        {
            var target = _history.Peek(delta);
            if (!_sftp.IsConnected || target == null)
                return;

            _navigatingHistory = true;
            try
            {
                if (await LoadDirectoryAsync(target))
                    _history.Move(delta);
            }
            finally
            {
                _navigatingHistory = false;
                RefreshState();
            }
        }

        private async Task OpenSelectedAsync(bool downloadFiles)
        {
            if (SelectedItem is not { } item)
            {
                ShowError("Select a folder to open.");
                return;
            }

            await OpenItemAsync(item, downloadFiles);
        }

        /// <summary>Double-click and Enter: open folders and links to folders, download files.</summary>
        private async Task ActivateAsync(RemoteFileItem? item)
        {
            if (item == null)
            {
                await OpenSelectedAsync(downloadFiles: true);
                return;
            }

            await OpenItemAsync(item, downloadFiles: true);
        }

        private async Task OpenItemAsync(RemoteFileItem item, bool downloadFiles)
        {
            if (item.IsParentEntry || item.IsDirectory)
            {
                await LoadDirectoryAsync(item.FullPath);
                return;
            }

            if (item.IsSymbolicLink)
            {
                Status.SetMessage($"Opening {item.Name}…");
                if (await _sftp.IsDirectoryPathAsync(item.FullPath))
                {
                    await LoadDirectoryAsync(item.FullPath);
                    return;
                }

                if (!downloadFiles)
                {
                    ShowError($"'{item.Name}' is a link to a file, not a folder.");
                    return;
                }
            }

            if (downloadFiles)
                await DownloadItemAsync(item);
        }

        private async Task<bool> LoadDirectoryAsync(string path, string? status = null)
        {
            if (!_sftp.IsConnected)
                return false;

            var alreadyBusy = Status.IsBusy;
            if (!alreadyBusy)
                SetBusy(true, "Loading…");

            try
            {
                var items = await _sftp.ListDirectoryAsync(path);

                Items = items;
                PathText = _sftp.CurrentPath;

                var count = items.Count(i => !i.IsParentEntry);
                Status.ItemCountText = count == 1 ? "1 item" : $"{count} items";

                RebuildBreadcrumbs(_sftp.CurrentPath);
                RecordHistory(_sftp.CurrentPath);
                Status.SetMessage(status ?? _sftp.CurrentPath);
                return true;
            }
            catch (Exception ex)
            {
                PathText = _sftp.CurrentPath;
                ShowError($"Could not open '{path}'.", ex);
                return false;
            }
            finally
            {
                if (!alreadyBusy)
                    SetBusy(false);
            }
        }

        private async Task SafeReloadAsync()
        {
            try
            {
                if (_sftp.IsConnected)
                    await LoadDirectoryAsync(_sftp.CurrentPath);
            }
            catch
            {
                // The original error is more useful than a follow-up refresh failure.
            }
        }

        private void RecordHistory(string path)
        {
            if (!_navigatingHistory)
                _history.Record(path);
        }

        private void RebuildBreadcrumbs(string path)
        {
            Breadcrumbs.Clear();
            Breadcrumbs.Add(new BreadcrumbItem("/", "/", showSeparator: false));

            var normalised = RemotePath.NormalisePath(path);
            if (normalised == "/")
                return;

            var accumulated = "";
            foreach (var segment in normalised.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                accumulated += "/" + segment;
                Breadcrumbs.Add(new BreadcrumbItem(segment, accumulated, showSeparator: true));
            }
        }
        #endregion

        #region " file operations "
        private async Task UploadAsync()
        {
            if (!_sftp.IsConnected)
                return;

            var files = _dialogs.PickFilesToUpload();
            if (files == null)
                return;

            await UploadFilesAsync(files);
        }

        private async Task DropFilesAsync(string[] paths)
        {
            if (!_sftp.IsConnected)
                return;

            var files = paths.Where(File.Exists).ToArray();
            var skippedFolders = paths.Length - files.Length;
            if (files.Length == 0)
            {
                ShowError("Only files can be uploaded. Folders are not supported.");
                return;
            }

            await UploadFilesAsync(files);

            if (skippedFolders > 0)
                Status.SetMessage($"Uploaded {files.Length} file(s). {skippedFolders} folder(s) were skipped.");
        }

        private async Task UploadFilesAsync(IReadOnlyList<string> localPaths)
        {
            if (localPaths.Count == 0)
                return;

            await RunBusyAsync("Uploading…", async cancellation =>
            {
                var uploaded = 0;
                try
                {
                    foreach (var localPath in localPaths)
                    {
                        cancellation.ThrowIfCancellationRequested();

                        var name = Path.GetFileName(localPath);
                        if (string.IsNullOrWhiteSpace(name))
                            continue;

                        var remotePath = RemotePath.CombinePath(_sftp.CurrentPath, name);
                        if (await _sftp.ExistsAsync(remotePath, cancellation))
                        {
                            if (!_dialogs.Confirm("File exists", $"'{name}' already exists in {_sftp.CurrentPath}. Overwrite it?"))
                                continue;
                        }

                        Status.SetMessage($"Uploading {name}…");
                        await _sftp.UploadFileAsync(localPath, remotePath, overwrite: true, cancellation);
                        uploaded++;
                    }

                    await LoadDirectoryAsync(_sftp.CurrentPath, uploaded == 1
                        ? "Uploaded 1 file."
                        : $"Uploaded {uploaded} files.");
                }
                catch (OperationCanceledException)
                {
                    await SafeReloadAsync();
                    Status.SetMessage($"Upload cancelled ({uploaded} uploaded).");
                }
                catch (Exception ex)
                {
                    await SafeReloadAsync();
                    ShowError("Upload failed.", ex);
                }
            }, cancellable: true);
        }

        private async Task DownloadSelectedAsync()
        {
            if (SelectedItem is not { } item)
            {
                ShowError("Select a file to download.");
                return;
            }

            await DownloadItemAsync(item);
        }

        private async Task DownloadItemAsync(RemoteFileItem item)
        {
            if (item.IsParentEntry || item.IsDirectory)
            {
                ShowError("Select a file to download. Folders cannot be downloaded.");
                return;
            }

            var target = _dialogs.PickDownloadTarget(item.Name);
            if (target == null)
                return;

            await RunBusyAsync($"Downloading {item.Name}…", async cancellation =>
            {
                try
                {
                    await _sftp.DownloadFileAsync(item.FullPath, target, cancellation);
                    Status.SetMessage($"Downloaded {item.Name} to {target}.");
                }
                catch (OperationCanceledException)
                {
                    Status.SetMessage("Download cancelled.");
                }
                catch (Exception ex)
                {
                    ShowError("Download failed.", ex);
                }
            }, cancellable: true);
        }

        private async Task CreateFolderAsync()
        {
            if (!_sftp.IsConnected)
                return;

            var name = _dialogs.Prompt("New folder", "Folder name:");
            if (name == null)
                return;

            if (!RemotePath.IsValidFileName(name, out var error))
            {
                ShowError(error ?? "Invalid folder name.");
                return;
            }

            var path = RemotePath.CombinePath(_sftp.CurrentPath, name);
            await RunBusyAsync("Creating folder…", async _ =>
            {
                try
                {
                    if (await _sftp.ExistsAsync(path))
                    {
                        ShowError($"'{name}' already exists.");
                        return;
                    }

                    await _sftp.CreateDirectoryAsync(path);
                    await LoadDirectoryAsync(_sftp.CurrentPath, $"Created folder '{name}'.");
                }
                catch (Exception ex)
                {
                    ShowError("Could not create the folder.", ex);
                }
            });
        }

        private async Task RenameSelectedAsync()
        {
            if (SelectedItem is not { } item || item.IsParentEntry)
            {
                ShowError("Select a file or folder to rename.");
                return;
            }

            var name = _dialogs.Prompt("Rename", "New name:", item.Name);
            if (name == null || name == item.Name)
                return;

            if (!RemotePath.IsValidFileName(name, out var error))
            {
                ShowError(error ?? "Invalid name.");
                return;
            }

            var newPath = RemotePath.CombinePath(_sftp.CurrentPath, name);
            await RunBusyAsync("Renaming…", async _ =>
            {
                try
                {
                    if (await _sftp.ExistsAsync(newPath))
                    {
                        ShowError($"'{name}' already exists.");
                        return;
                    }

                    await _sftp.RenameAsync(item.FullPath, newPath);
                    await LoadDirectoryAsync(_sftp.CurrentPath, $"Renamed to '{name}'.");
                }
                catch (Exception ex)
                {
                    ShowError("Could not rename the item.", ex);
                }
            });
        }

        private async Task DeleteSelectedAsync()
        {
            if (SelectedItem is not { } item || item.IsParentEntry)
            {
                ShowError("Select a file or folder to delete.");
                return;
            }

            string title;
            string message;
            if (item.IsSymbolicLink)
            {
                title = "Delete link?";
                message =
                    $"Delete the link '{item.Name}'?\n\n" +
                    "The shortcut will be removed. The file or folder it points to will not be deleted.";
            }
            else if (item.IsDirectory)
            {
                title = "Delete folder?";
                message =
                    $"Are you sure you want to delete the folder '{item.Name}'?\n\n" +
                    "This will permanently delete the folder and everything inside it, including all files and subfolders. This cannot be undone.";
            }
            else
            {
                title = "Delete file?";
                message = $"Delete the file '{item.Name}'?\n\nThis cannot be undone.";
            }

            if (!_dialogs.Confirm(title, message, DialogSeverity.Warning, defaultToNo: true))
                return;

            await RunBusyAsync($"Deleting {item.Name}…", async cancellation =>
            {
                try
                {
                    var progress = new Progress<string>(Status.SetMessage);
                    var deleted = await _sftp.DeleteAsync(item, progress, cancellation);
                    var noun = deleted == 1 ? "item" : "items";

                    await LoadDirectoryAsync(_sftp.CurrentPath, $"Deleted '{item.Name}' ({deleted} {noun}).");
                }
                catch (OperationCanceledException)
                {
                    await SafeReloadAsync();
                    Status.SetMessage("Delete cancelled.");
                }
                catch (Exception ex)
                {
                    await SafeReloadAsync();
                    ShowError("Could not delete the item.", ex);
                }
            }, cancellable: true);
        }
        #endregion

        #region " busy state, errors and lifetime "
        private async Task RunBusyAsync(string status, Func<CancellationToken, Task> action, bool cancellable = false)
        {
            if (Status.IsBusy)
                return;

            using var operation = cancellable ? new CancellationTokenSource() : null;
            _operation = operation;
            Status.CanCancel = cancellable;
            SetBusy(true, status);
            try
            {
                await action(operation?.Token ?? CancellationToken.None);
            }
            finally
            {
                _operation = null;
                Status.CanCancel = false;
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy, string? status = null)
        {
            Status.IsBusy = busy;

            if (status != null)
                Status.SetMessage(status);

            RefreshState();
        }

        /// <summary>Re-evaluates everything that depends on the connection, the busy flag or the history.</summary>
        private void RefreshState()
        {
            Connection.IsEditable = !Status.IsBusy && !_sftp.IsConnected;

            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(CanInteract));
            OnPropertyChanged(nameof(Title));

            // Commands requery through CommandManager, so one call refreshes them all.
            ConnectCommand.RaiseCanExecuteChanged();
        }

        private void ShowError(string message, Exception? exception = null)
        {
            var detail = exception == null || string.IsNullOrWhiteSpace(exception.Message)
                ? message
                : $"{message}\n\n{exception.Message}";

            Status.SetError(message);
            _dialogs.ShowError(detail);
        }

        private void OnWindowClosing(CancelEventArgs e)
        {
            if (Status.IsBusy && !_dialogs.Confirm("SFTP Viewer", "An operation is still running. Close anyway?", defaultToNo: true))
                e.Cancel = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _operation?.Cancel();
            _sftp.Dispose();
        }
        #endregion
    }
}
