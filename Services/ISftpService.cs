using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SftpViewer.Models;

namespace SftpViewer.Services
{
    public interface ISftpService : IDisposable
    {
        bool IsConnected { get; }
        string CurrentPath { get; }
        string HomePath { get; }
        string? Host { get; }
        int Port { get; }
        string? Username { get; }

        /// <summary>
        /// Called on a background thread during <see cref="ConnectAsync"/> with the host, the SHA-256
        /// fingerprint and the key type. Return true to trust the host key.
        /// </summary>
        Func<string, string, string, bool>? ConfirmHostKey { get; set; }

        Task ConnectAsync(string host, int port, string username, string password, CancellationToken cancellationToken = default);
        Task DisconnectAsync();
        Task<IReadOnlyList<RemoteFileItem>> ListDirectoryAsync(string path, CancellationToken cancellationToken = default);
        Task UploadFileAsync(string localPath, string remotePath, bool overwrite = true, CancellationToken cancellationToken = default);
        Task DownloadFileAsync(string remotePath, string localPath, CancellationToken cancellationToken = default);
        Task CreateDirectoryAsync(string path, CancellationToken cancellationToken = default);
        Task RenameAsync(string oldPath, string newPath, CancellationToken cancellationToken = default);
        Task<int> DeleteAsync(RemoteFileItem item, IProgress<string>? progress = null, CancellationToken cancellationToken = default);
        Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);
        Task<bool> IsDirectoryPathAsync(string path, CancellationToken cancellationToken = default);
    }
}
