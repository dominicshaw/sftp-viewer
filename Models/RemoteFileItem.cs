namespace SftpViewer.Models
{
    public sealed class RemoteFileItem
    {
        public required string Name { get; init; }
        public required string FullPath { get; init; }
        public required bool IsDirectory { get; init; }
        public required bool IsSymbolicLink { get; init; }
        public required long Length { get; init; }
        public required DateTime ModifiedLocal { get; init; }
        public required string Permissions { get; init; }
        public bool IsParentEntry { get; init; }

        /// <summary>Folders, the parent (`..`) row, and symbolic links (which may point at a folder).</summary>
        public bool IsNavigable => IsParentEntry || IsDirectory || IsSymbolicLink;

        public string TypeDisplay =>
            IsParentEntry ? "Folder" : IsSymbolicLink ? "Link" : IsDirectory ? "Folder" : "File";

        public string SizeDisplay => IsParentEntry || IsDirectory ? "—" : FormatSize(Length);

        public string ModifiedDisplay =>
            IsParentEntry || ModifiedLocal == default ? "—" : ModifiedLocal.ToString("yyyy-MM-dd HH:mm");

        /// <summary>Segoe MDL2 Assets glyph (folder, document or link).</summary>
        public string Glyph =>
            IsParentEntry || IsDirectory ? "\uE8B7" : IsSymbolicLink ? "\uE71B" : "\uE8A5";

        public static RemoteFileItem Parent(string parentPath)
        {
            return new RemoteFileItem
            {
                Name = "..",
                FullPath = parentPath,
                IsDirectory = true,
                IsSymbolicLink = false,
                Length = 0,
                ModifiedLocal = default,
                Permissions = "",
                IsParentEntry = true
            };
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024)
            {
                return $"{bytes} B";
            }

            string[] units = ["KB", "MB", "GB", "TB"];
            double value = bytes;
            var unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return $"{value:0.##} {units[unit]}";
        }
    }
}
