using System.Windows;
using System.Windows.Input;

namespace SftpViewer.Behaviors
{
    /// <summary>
    /// Routes files dropped onto an element to a command. The command parameter is the
    /// <c>string[]</c> of dropped paths; the drop effect follows the command's CanExecute.
    /// </summary>
    public static class FileDropBehavior
    {
        public static readonly DependencyProperty DropCommandProperty = DependencyProperty.RegisterAttached(
            "DropCommand", typeof(ICommand), typeof(FileDropBehavior), new PropertyMetadata(null, OnDropCommandChanged));

        public static ICommand? GetDropCommand(DependencyObject d)
        {
            return (ICommand?)d.GetValue(DropCommandProperty);
        }

        public static void SetDropCommand(DependencyObject d, ICommand? value)
        {
            d.SetValue(DropCommandProperty, value);
        }

        private static void OnDropCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not UIElement element)
                return;

            element.DragOver -= OnDragOver;
            element.Drop -= OnDrop;

            if (e.NewValue == null)
                return;

            element.DragOver += OnDragOver;
            element.Drop += OnDrop;
        }

        private static void OnDragOver(object sender, DragEventArgs e)
        {
            var command = GetDropCommand((DependencyObject)sender);
            var paths = GetPaths(e);

            var canDrop = command != null && paths != null && command.CanExecute(paths);
            e.Effects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private static void OnDrop(object sender, DragEventArgs e)
        {
            var command = GetDropCommand((DependencyObject)sender);
            var paths = GetPaths(e);

            if (command == null || paths == null || !command.CanExecute(paths))
                return;

            e.Handled = true;
            command.Execute(paths);
        }

        private static string[]? GetPaths(DragEventArgs e)
        {
            return e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
        }
    }
}
