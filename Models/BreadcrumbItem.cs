namespace SftpViewer.Models
{
    public class BreadcrumbItem
    {
        public BreadcrumbItem(string label, string path, bool showSeparator)
        {
            Label = label;
            Path = path;
            ShowSeparator = showSeparator;
        }

        public string Label { get; }
        public string Path { get; }

        /// <summary>True for every crumb after the root, so the view can draw a "›" before it.</summary>
        public bool ShowSeparator { get; }
    }
}
