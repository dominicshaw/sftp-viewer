using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Renci.SshNet.Common;
using SftpViewer.Models;
using SftpViewer.Services;

namespace SftpViewer;

public partial class MainWindow : Window
{
    private readonly SftpService _sftp = new();
    private readonly List<string> _history = [];
    private int _historyIndex = -1;
    private bool _navigatingHistory;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        _sftp.ConfirmHostKey = ConfirmHostKey;
        Closed += (_, _) => _sftp.Dispose();
        UpdateUiState();
    }

    private RemoteFileItem? SelectedItem => FileList.SelectedItem as RemoteFileItem;

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        if (_sftp.IsConnected)
        {
            await DisconnectAsync();
            return;
        }

        var host = HostBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(host))
        {
            ShowError("Please enter a host name or IP address.");
            HostBox.Focus();
            return;
        }

        if (!int.TryParse(PortBox.Text.Trim(), out var port) || port is < 1 or > 65535)
        {
            ShowError("Port must be a number between 1 and 65535.");
            PortBox.Focus();
            return;
        }

        var username = UsernameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            ShowError("Please enter a username.");
            UsernameBox.Focus();
            return;
        }

        var password = PasswordBox.Password;
        if (string.IsNullOrEmpty(password))
        {
            ShowError("Please enter a password.");
            PasswordBox.Focus();
            return;
        }

        await RunBusyAsync("Connecting…", async () =>
        {
            try
            {
                await _sftp.ConnectAsync(host, port, username, password);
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
        await RunBusyAsync("Disconnecting…", async () =>
        {
            await _sftp.DisconnectAsync();
            FileList.ItemsSource = null;
            PathBox.Text = "";
            ItemCountText.Text = "";
            _history.Clear();
            _historyIndex = -1;
            BreadcrumbPanel.Children.Clear();
            SetStatus("Disconnected.");
        });
    }

    private async void Up_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        await LoadDirectoryAsync(SftpService.GetParentPath(_sftp.CurrentPath));
    }

    private async void Home_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        await LoadDirectoryAsync(_sftp.HomePath);
    }

    private async void Back_Click(object sender, RoutedEventArgs e)
        => await GoHistoryAsync(-1);

    private async void Forward_Click(object sender, RoutedEventArgs e)
        => await GoHistoryAsync(1);

    private async void Refresh_Click(object sender, RoutedEventArgs e)
        => await RefreshAsync();

    private async void Go_Click(object sender, RoutedEventArgs e)
        => await GoToEnteredPathAsync();

    private async void Open_Click(object sender, RoutedEventArgs e)
        => await OpenSelectedAsync(downloadFiles: false);

    private async void PathBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await GoToEnteredPathAsync();
        }
    }

    private async Task GoToEnteredPathAsync()
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        await LoadDirectoryAsync(SftpService.NormalisePath(PathBox.Text));
    }

    private async Task RefreshAsync()
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        await LoadDirectoryAsync(_sftp.CurrentPath);
    }

    private async void FileListRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGridRow { Item: RemoteFileItem item })
        {
            return;
        }

        e.Handled = true;
        await OpenItemAsync(item, downloadFiles: true);
    }

    private void FileList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        => UpdateUiState();

    private void FileList_DragOver(object sender, DragEventArgs e)
    {
        var canDrop = !_busy && _sftp.IsConnected && e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void FileList_Drop(object sender, DragEventArgs e)
    {
        if (!_sftp.IsConnected || !e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
        {
            return;
        }

        var files = paths.Where(File.Exists).ToArray();
        var skippedFolders = paths.Length - files.Length;
        if (files.Length == 0)
        {
            ShowError("Only files can be uploaded. Folders are not supported.");
            return;
        }

        await UploadFilesAsync(files);
        if (skippedFolders > 0)
        {
            SetStatus($"Uploaded {files.Length} file(s). {skippedFolders} folder(s) were skipped.");
        }
    }

    private async void FileList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            await RefreshAsync();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await OpenSelectedAsync(downloadFiles: true);
        }
        else if (e.Key == Key.Delete)
        {
            e.Handled = true;
            await DeleteSelectedAsync();
        }
        else if (e.Key == Key.F2)
        {
            e.Handled = true;
            await RenameSelectedAsync();
        }
        else if (e.Key == Key.Back)
        {
            e.Handled = true;
            if (_sftp.IsConnected)
            {
                await LoadDirectoryAsync(SftpService.GetParentPath(_sftp.CurrentPath));
            }
        }
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Left && (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
        {
            e.Handled = true;
            await GoHistoryAsync(-1);
        }
        else if (e.Key == Key.Right && (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
        {
            e.Handled = true;
            await GoHistoryAsync(1);
        }
    }

    private async void Upload_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Upload files",
            Multiselect = true,
            Filter = "All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        await UploadFilesAsync(dialog.FileNames);
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { } item)
        {
            ShowError("Select a file to download.");
            return;
        }

        await DownloadItemAsync(item);
    }

    private async void NewFolder_Click(object sender, RoutedEventArgs e)
        => await CreateFolderAsync();

    private async void Rename_Click(object sender, RoutedEventArgs e)
        => await RenameSelectedAsync();

    private async void Delete_Click(object sender, RoutedEventArgs e)
        => await DeleteSelectedAsync();

    private async Task UploadFilesAsync(IReadOnlyList<string> localPaths)
    {
        if (localPaths.Count == 0)
        {
            return;
        }

        await RunBusyAsync("Uploading…", async () =>
        {
            var uploaded = 0;
            try
            {
                foreach (var localPath in localPaths)
                {
                    var name = Path.GetFileName(localPath);
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    var remotePath = SftpService.CombinePath(_sftp.CurrentPath, name);
                    if (await _sftp.ExistsAsync(remotePath))
                    {
                        var overwrite = MessageBox.Show(
                            this,
                            $"'{name}' already exists in {_sftp.CurrentPath}. Overwrite it?",
                            "File exists",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                        if (overwrite != MessageBoxResult.Yes)
                        {
                            continue;
                        }
                    }

                    SetStatus($"Uploading {name}…");
                    await _sftp.UploadFileAsync(localPath, remotePath, overwrite: true);
                    uploaded++;
                }

                await LoadDirectoryAsync(_sftp.CurrentPath, uploaded == 1
                    ? "Uploaded 1 file."
                    : $"Uploaded {uploaded} files.");
            }
            catch (Exception ex)
            {
                await SafeReloadAsync();
                ShowError("Upload failed.", ex);
            }
        });
    }

    private async Task DownloadItemAsync(RemoteFileItem item)
    {
        if (item.IsParentEntry || item.IsDirectory)
        {
            ShowError("Select a file to download. Folders cannot be downloaded.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Download file",
            FileName = item.Name,
            Filter = "All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        await RunBusyAsync($"Downloading {item.Name}…", async () =>
        {
            try
            {
                await _sftp.DownloadFileAsync(item.FullPath, dialog.FileName);
                SetStatus($"Downloaded {item.Name} to {dialog.FileName}.");
            }
            catch (Exception ex)
            {
                ShowError("Download failed.", ex);
            }
        });
    }

    private async Task CreateFolderAsync()
    {
        if (!_sftp.IsConnected)
        {
            return;
        }

        var name = InputDialog.Prompt(this, "New folder", "Folder name:");
        if (name is null)
        {
            return;
        }

        if (!SftpService.IsValidFileName(name, out var error))
        {
            ShowError(error ?? "Invalid folder name.");
            return;
        }

        var path = SftpService.CombinePath(_sftp.CurrentPath, name);
        await RunBusyAsync("Creating folder…", async () =>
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

        var name = InputDialog.Prompt(this, "Rename", "New name:", item.Name);
        if (name is null || name == item.Name)
        {
            return;
        }

        if (!SftpService.IsValidFileName(name, out var error))
        {
            ShowError(error ?? "Invalid name.");
            return;
        }

        var newPath = SftpService.CombinePath(_sftp.CurrentPath, name);
        await RunBusyAsync("Renaming…", async () =>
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

        var confirm = MessageBox.Show(
            this,
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        await RunBusyAsync($"Deleting {item.Name}…", async () =>
        {
            try
            {
                var progress = new Progress<string>(SetStatus);
                var deleted = await _sftp.DeleteAsync(item, progress);
                var noun = deleted == 1 ? "item" : "items";
                await LoadDirectoryAsync(_sftp.CurrentPath, $"Deleted '{item.Name}' ({deleted} {noun}).");
            }
            catch (OperationCanceledException)
            {
                await SafeReloadAsync();
                SetStatus("Delete cancelled.");
            }
            catch (Exception ex)
            {
                await SafeReloadAsync();
                ShowError("Could not delete the item.", ex);
            }
        });
    }

    private async Task<bool> LoadDirectoryAsync(string path, string? status = null)
    {
        if (!_sftp.IsConnected)
        {
            return false;
        }

        var alreadyBusy = _busy;
        if (!alreadyBusy)
        {
            SetBusy(true, "Loading…");
        }

        try
        {
            var items = await _sftp.ListDirectoryAsync(path);
            FileList.ItemsSource = items;
            PathBox.Text = _sftp.CurrentPath;
            var count = items.Count(i => !i.IsParentEntry);
            ItemCountText.Text = count == 1 ? "1 item" : $"{count} items";
            RebuildBreadcrumbs(_sftp.CurrentPath);
            RecordHistory(_sftp.CurrentPath);
            SetStatus(status ?? _sftp.CurrentPath);
            return true;
        }
        catch (Exception ex)
        {
            PathBox.Text = _sftp.CurrentPath;
            ShowError($"Could not open '{path}'.", ex);
            return false;
        }
        finally
        {
            if (!alreadyBusy)
            {
                SetBusy(false);
            }
        }
    }

    private async Task SafeReloadAsync()
    {
        try
        {
            if (_sftp.IsConnected)
            {
                await LoadDirectoryAsync(_sftp.CurrentPath);
            }
        }
        catch
        {
            // The original error is more useful than a follow-up refresh failure.
        }
    }

    private async Task RunBusyAsync(string status, Func<Task> action)
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true, status);
        try
        {
            await action();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private bool ConfirmHostKey(string host, string fingerprint, string keyType)
    {
        var accepted = false;
        Dispatcher.Invoke(() =>
        {
            var message =
                $"The host key for '{host}' has not been verified before.\n\n" +
                $"Key type: {keyType}\n" +
                $"SHA-256 fingerprint:\n{fingerprint}\n\n" +
                "Do you trust this host and want to continue connecting?";

            accepted = MessageBox.Show(
                this,
                message,
                "Verify host key",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No) == MessageBoxResult.Yes;
        });

        return accepted;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        BusyBar.IsIndeterminate = busy;
        if (status is not null)
        {
            SetStatus(status);
        }

        UpdateUiState();
    }

    private void SetStatus(string message)
    {
        StatusText.Text = message;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush");
    }

    private void ShowError(string message, Exception? exception = null)
    {
        var detail = exception is null || string.IsNullOrWhiteSpace(exception.Message)
            ? message
            : $"{message}\n\n{exception.Message}";

        StatusText.Text = message;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
        MessageBox.Show(this, detail, "SFTP Viewer", MessageBoxButton.OK, MessageBoxImage.Error);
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

    private async Task OpenItemAsync(RemoteFileItem item, bool downloadFiles)
    {
        if (item.IsParentEntry || item.IsDirectory)
        {
            await LoadDirectoryAsync(item.FullPath);
            return;
        }

        if (item.IsSymbolicLink)
        {
            SetStatus($"Opening {item.Name}…");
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
        {
            await DownloadItemAsync(item);
        }
    }

    private async Task GoHistoryAsync(int delta)
    {
        var next = _historyIndex + delta;
        if (!_sftp.IsConnected || next < 0 || next >= _history.Count)
        {
            return;
        }

        _navigatingHistory = true;
        try
        {
            if (await LoadDirectoryAsync(_history[next]))
            {
                _historyIndex = next;
            }
        }
        finally
        {
            _navigatingHistory = false;
            UpdateUiState();
        }
    }

    private void RecordHistory(string path)
    {
        if (_navigatingHistory)
        {
            return;
        }

        if (_historyIndex >= 0 && _historyIndex < _history.Count && _history[_historyIndex] == path)
        {
            return;
        }

        if (_historyIndex < _history.Count - 1)
        {
            _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
        }

        _history.Add(path);
        _historyIndex = _history.Count - 1;
    }

    private void RebuildBreadcrumbs(string path)
    {
        BreadcrumbPanel.Children.Clear();
        AddBreadcrumb("/", "/");

        var normalised = SftpService.NormalisePath(path);
        if (normalised == "/")
        {
            return;
        }

        var accumulated = "";
        foreach (var segment in normalised.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            accumulated += "/" + segment;
            var separator = new TextBlock
            {
                Text = "›",
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush")
            };
            BreadcrumbPanel.Children.Add(separator);
            AddBreadcrumb(segment, accumulated);
        }
    }

    private void AddBreadcrumb(string label, string path)
    {
        var button = new Button
        {
            Content = label,
            Tag = path,
            Style = (Style)FindResource("BreadcrumbButton"),
            ToolTip = path
        };
        button.Click += async (_, _) =>
        {
            if (_sftp.IsConnected && !_busy)
            {
                await LoadDirectoryAsync(path);
            }
        };
        BreadcrumbPanel.Children.Add(button);
    }

    private void UpdateUiState()
    {
        var connected = _sftp.IsConnected;
        var idle = !_busy;
        var item = SelectedItem;
        var isParent = item is { IsParentEntry: true };
        var hasSelection = item is not null && !isParent;
        var canDownload = item is { IsParentEntry: false, IsDirectory: false };
        var canOpen = item is { IsNavigable: true };

        HostBox.IsEnabled = idle && !connected;
        PortBox.IsEnabled = idle && !connected;
        UsernameBox.IsEnabled = idle && !connected;
        PasswordBox.IsEnabled = idle && !connected;

        ConnectButton.IsEnabled = idle;
        ConnectButton.Content = connected ? "Disconnect" : "Connect";
        ConnectButton.Style = (Style)FindResource(connected ? "ToolbarButton" : "AccentButton");

        FileToolbar.IsEnabled = connected && idle;
        NavBar.IsEnabled = connected && idle;
        BreadcrumbPanel.IsEnabled = connected && idle;
        FileList.IsEnabled = connected && idle;
        FileList.AllowDrop = connected && idle;

        if (BackButton is not null)
        {
            BackButton.IsEnabled = connected && idle && _historyIndex > 0;
        }

        if (ForwardButton is not null)
        {
            ForwardButton.IsEnabled = connected && idle && _historyIndex >= 0 && _historyIndex < _history.Count - 1;
        }

        if (OpenButton is not null)
        {
            OpenButton.IsEnabled = connected && idle && canOpen;
        }

        if (DownloadButton is not null)
        {
            DownloadButton.IsEnabled = connected && idle && canDownload;
        }

        if (ContextOpen is not null)
        {
            ContextOpen.IsEnabled = connected && idle && canOpen;
            ContextOpen.Header = item switch
            {
                { IsParentEntry: true } => "Open parent folder",
                { IsDirectory: true } => "Open folder",
                { IsSymbolicLink: true } => "Open",
                _ => "Open"
            };
        }

        if (ContextDownload is not null)
        {
            ContextDownload.IsEnabled = connected && idle && canDownload;
        }

        if (ContextRename is not null)
        {
            ContextRename.IsEnabled = connected && idle && hasSelection;
        }

        if (ContextDelete is not null)
        {
            ContextDelete.IsEnabled = connected && idle && hasSelection;
            ContextDelete.Header = SelectedItem switch
            {
                { IsSymbolicLink: true } => "Delete link…",
                { IsDirectory: true } => "Delete folder…",
                { } => "Delete…",
                _ => "Delete…"
            };
        }

        if (DeleteButton is not null)
        {
            DeleteButton.IsEnabled = connected && idle && hasSelection;
            DeleteButton.Content = SelectedItem is { IsDirectory: true, IsSymbolicLink: false }
                ? "Delete folder"
                : "Delete";
            DeleteButton.ToolTip = SelectedItem switch
            {
                { IsSymbolicLink: true } => "Delete the selected link (the target is left alone)",
                { IsDirectory: true } => "Delete the selected folder and everything inside it",
                { } => "Delete the selected file",
                _ => "Delete the selected file or folder"
            };
        }

        Title = connected && !string.IsNullOrWhiteSpace(_sftp.Host)
            ? $"SFTP Viewer – {_sftp.Username}@{_sftp.Host}:{_sftp.Port}"
            : "SFTP Viewer";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_busy)
        {
            var result = MessageBox.Show(
                this,
                "An operation is still running. Close anyway?",
                "SFTP Viewer",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (result != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        base.OnClosing(e);
    }
}
