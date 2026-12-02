using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SftpViewer.Behaviors
{
    /// <summary>
    /// Executes a command with the row's item when a <see cref="DataGrid"/> row is double-clicked.
    /// Double-clicks on headers or empty space are ignored.
    /// </summary>
    public static class RowDoubleClickBehavior
    {
        public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
            "Command", typeof(ICommand), typeof(RowDoubleClickBehavior), new PropertyMetadata(null, OnCommandChanged));

        public static ICommand? GetCommand(DependencyObject d)
        {
            return (ICommand?)d.GetValue(CommandProperty);
        }

        public static void SetCommand(DependencyObject d, ICommand? value)
        {
            d.SetValue(CommandProperty, value);
        }

        private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not DataGrid grid)
                return;

            grid.MouseDoubleClick -= OnMouseDoubleClick;

            if (e.NewValue != null)
                grid.MouseDoubleClick += OnMouseDoubleClick;
        }

        private static void OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var grid = (DataGrid)sender;
            var command = GetCommand(grid);

            var row = FindRow(e.OriginalSource as DependencyObject);
            if (command == null || row == null || !command.CanExecute(row.Item))
                return;

            e.Handled = true;
            command.Execute(row.Item);
        }

        private static DataGridRow? FindRow(DependencyObject? source)
        {
            while (source != null && source is not DataGridRow)
                source = source is Visual or System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(source)
                    : LogicalTreeHelper.GetParent(source);

            return source as DataGridRow;
        }
    }
}
