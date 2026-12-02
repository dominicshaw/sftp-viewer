using System.IO;
using Renci.SshNet;
using Renci.SshNet.Sftp;
using SftpViewer.Models;

namespace SftpViewer.Services;

/// <summary>
/// Thin, thread-safe wrapper around SSH.NET's <see cref="SftpClient"/>.
/// All public methods are safe to await from the UI thread.
/// </summary>
public sealed class SftpService : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<string> _acceptedHostKeys = new(StringComparer.Ordinal);
    private SftpClient? _client;
    private bool _disposed;

    public bool IsConnected => _client is { IsConnected: true };

    public string CurrentPath { get; private set; } = "/";

    public string HomePath { get; private set; } = "/";

    public string? Host { get; private set; }

    public int Port { get; private set; }

    public string? Username { get; private set; }

    /// <summary>
    /// Called on a background thread during <see cref="ConnectAsync"/>.
    /// The UI should marshal to the dispatcher before showing a dialog.
    /// Return true to trust the host key.
    /// </summary>
    public Func<string, string, string, bool>? ConfirmHostKey { get; set; }

    public async Task ConnectAsync(string host, int port, string username, string password, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DisconnectCore();

            var client = new SftpClient(host.Trim(), port, username, password);
            client.HostKeyReceived += (_, e) =>
            {
                var fingerprint = "SHA256:" + e.FingerPrintSHA256;
                var cacheKey = $"{host.Trim()}:{port}:{e.HostKeyName}:{fingerprint}";
                if (_acceptedHostKeys.Contains(cacheKey))
                {
                    e.CanTrust = true;
                    return;
                }

                var keyType = string.IsNullOrWhiteSpace(e.HostKeyName)
                    ? "unknown"
                    : $"{e.HostKeyName} ({e.KeyLength}-bit)";

                var trusted = ConfirmHostKey?.Invoke(host.Trim(), fingerprint, keyType) == true;
                if (trusted)
                {
                    _acceptedHostKeys.Add(cacheKey);
                }

                e.CanTrust = trusted;
            };

            try
            {
                await Task.Run(() => client.Connect(), cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                client.Dispose();
                throw;
            }

            _client = client;
            Host = host.Trim();
            Port = port;
            Username = username;
            HomePath = string.IsNullOrEmpty(client.WorkingDirectory) ? "/" : client.WorkingDirectory;
            CurrentPath = HomePath;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            DisconnectCore();
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<IReadOnlyList<RemoteFileItem>> ListDirectoryAsync(string path, CancellationToken cancellationToken = default)
    {
        return RunAsync(() =>
        {
            var normalised = NormalisePath(path);
            var items = _client!.ListDirectory(normalised)
                .Where(f => f.Name is not "." and not "..")
                .Select(f => ToItem(normalised, f))
                .OrderByDescending(i => i.IsDirectory)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (normalised != "/")
            {
                items.Insert(0, RemoteFileItem.Parent(GetParentPath(normalised)));
            }

            CurrentPath = normalised;
            return (IReadOnlyList<RemoteFileItem>)items;
        }, cancellationToken);
    }

    public Task UploadFileAsync(string localPath, string remotePath, bool overwrite = true, CancellationToken cancellationToken = default)
    {
        return RunAsync(() =>
        {
            using var stream = File.OpenRead(localPath);
            _client!.UploadFile(stream, remotePath, canOverride: overwrite);
        }, cancellationToken);
    }

    public Task DownloadFileAsync(string remotePath, string localPath, CancellationToken cancellationToken = default)
    {
        return RunAsync(() =>
        {
            var directory = Path.GetDirectoryName(localPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var stream = File.Create(localPath);
            _client!.DownloadFile(remotePath, stream);
        }, cancellationToken);
    }

    public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(() => _client!.CreateDirectory(path), cancellationToken);

    public Task RenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
        => RunAsync(() => _client!.RenameFile(oldPath, newPath), cancellationToken);

    /// <summary>
    /// Deletes a file, a symbolic link, or a directory tree.
    /// Symbolic links are unlinked with <c>DeleteFile</c> and are never followed.
    /// Returns the number of items removed (the directory itself plus descendants).
    /// </summary>
    public Task<int> DeleteAsync(
        RemoteFileItem item,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return RunAsync(() =>
        {
            var path = NormalisePath(item.FullPath);
            EnsureSafeToDelete(path);

            if (item.IsSymbolicLink || !item.IsDirectory)
            {
                progress?.Report($"Deleting {item.Name}…");
                _client!.DeleteFile(path);
                return 1;
            }

            return DeleteDirectoryRecursive(path, progress, cancellationToken);
        }, cancellationToken);
    }

    public Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default)
        => RunAsync(() => _client!.Exists(path), cancellationToken);

    /// <summary>
    /// Returns true if <paramref name="path"/> is a directory, following symbolic links
    /// (SFTP STAT). Used to open a symlink that points at a folder.
    /// </summary>
    public Task<bool> IsDirectoryPathAsync(string path, CancellationToken cancellationToken = default)
    {
        return RunAsync(() =>
        {
            try
            {
                var attributes = _client!.GetAttributes(NormalisePath(path));
                return attributes.IsDirectory;
            }
            catch
            {
                return false;
            }
        }, cancellationToken);
    }

    public static string CombinePath(string basePath, string name)
    {
        if (string.IsNullOrWhiteSpace(basePath) || basePath == "/")
        {
            return "/" + name.Trim('/');
        }

        return basePath.TrimEnd('/') + "/" + name.Trim('/');
    }

    public static string GetParentPath(string path)
    {
        var normalised = NormalisePath(path);
        if (normalised == "/")
        {
            return "/";
        }

        var lastSlash = normalised.LastIndexOf('/');
        return lastSlash <= 0 ? "/" : normalised[..lastSlash];
    }

    public static string NormalisePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        var trimmed = path.Replace('\\', '/').Trim();
        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        var parts = new List<string>();
        foreach (var segment in trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(segment);
        }

        return parts.Count == 0 ? "/" : "/" + string.Join('/', parts);
    }

    public static bool IsValidFileName(string name, out string? error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Name cannot be empty.";
            return false;
        }

        if (name is "." or "..")
        {
            error = "Name cannot be '.' or '..'.";
            return false;
        }

        if (name.IndexOfAny(['/', '\\']) >= 0)
        {
            error = "Name cannot contain path separators.";
            return false;
        }

        error = null;
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisconnectCore();
        _gate.Dispose();
    }

    private int DeleteDirectoryRecursive(
        string path,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        path = NormalisePath(path);
        EnsureSafeToDelete(path);
        cancellationToken.ThrowIfCancellationRequested();

        // Snapshot the listing first. Deleting children while a ListDirectory
        // enumerator is still open fails on many SFTP servers with
        // "directory not empty" once the parent is removed.
        var children = _client!.ListDirectory(path)
            .Where(child => child.Name is not "." and not "..")
            .ToList();

        var deleted = 0;
        foreach (var child in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var childPath = CombinePath(path, child.Name);

            if (child.IsSymbolicLink)
            {
                // Unlink the symlink itself; never recurse into the target.
                progress?.Report($"Deleting {child.Name}… ({deleted} items)");
                _client.DeleteFile(childPath);
                deleted++;
            }
            else if (child.IsDirectory)
            {
                deleted += DeleteDirectoryRecursive(childPath, progress, cancellationToken);
            }
            else
            {
                progress?.Report($"Deleting {child.Name}… ({deleted} items)");
                _client.DeleteFile(childPath);
                deleted++;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report($"Removing folder {path}… ({deleted} items)");
        _client.DeleteDirectory(path);
        return deleted + 1;
    }

    private static void EnsureSafeToDelete(string path)
    {
        var normalised = NormalisePath(path);
        if (normalised == "/")
        {
            throw new InvalidOperationException("Refusing to delete the remote root directory ('/').");
        }

        var name = normalised[(normalised.LastIndexOf('/') + 1)..];
        if (string.IsNullOrEmpty(name) || name is "." or "..")
        {
            throw new InvalidOperationException($"Refusing to delete '{path}'.");
        }
    }

    private async Task RunAsync(Action action, CancellationToken cancellationToken)
    {
        await RunAsync(() =>
        {
            action();
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T> RunAsync<T>(Func<T> action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_client is not { IsConnected: true })
            {
                throw new InvalidOperationException("Not connected to an SFTP server.");
            }

            return await Task.Run(action, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void DisconnectCore()
    {
        if (_client is null)
        {
            CurrentPath = "/";
            HomePath = "/";
            Host = null;
            Port = 0;
            Username = null;
            return;
        }

        try
        {
            if (_client.IsConnected)
            {
                _client.Disconnect();
            }
        }
        catch
        {
            // Best-effort disconnect on close or reconnect.
        }
        finally
        {
            _client.Dispose();
            _client = null;
            CurrentPath = "/";
            HomePath = "/";
            Host = null;
            Port = 0;
            Username = null;
        }
    }

    private static RemoteFileItem ToItem(string parentPath, ISftpFile file)
    {
        return new RemoteFileItem
        {
            Name = file.Name,
            FullPath = CombinePath(parentPath, file.Name),
            IsDirectory = file.IsDirectory,
            IsSymbolicLink = file.IsSymbolicLink,
            Length = file.Length,
            ModifiedLocal = file.LastWriteTimeUtc.ToLocalTime(),
            Permissions = FormatPermissions(file)
        };
    }

    private static string FormatPermissions(ISftpFile file)
    {
        var attributes = file.Attributes;
        var type = file.IsDirectory ? 'd' : file.IsSymbolicLink ? 'l' : '-';
        return string.Create(10, (type, attributes), static (span, state) =>
        {
            var a = state.attributes;
            span[0] = state.type;
            span[1] = a.OwnerCanRead ? 'r' : '-';
            span[2] = a.OwnerCanWrite ? 'w' : '-';
            span[3] = a.OwnerCanExecute ? 'x' : '-';
            span[4] = a.GroupCanRead ? 'r' : '-';
            span[5] = a.GroupCanWrite ? 'w' : '-';
            span[6] = a.GroupCanExecute ? 'x' : '-';
            span[7] = a.OthersCanRead ? 'r' : '-';
            span[8] = a.OthersCanWrite ? 'w' : '-';
            span[9] = a.OthersCanExecute ? 'x' : '-';
        });
    }
}
