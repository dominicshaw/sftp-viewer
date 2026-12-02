using System.Collections.Generic;

namespace SftpViewer.Services
{
    /// <summary>Pure helpers for POSIX-style remote paths.</summary>
    public static class RemotePath
    {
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
    }
}
