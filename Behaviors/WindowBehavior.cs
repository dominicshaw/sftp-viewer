using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace SftpViewer.Behaviors
{
    /// <summary>
    /// Window lifetime hooks as commands. <c>ClosingCommand</c> receives the <see cref="CancelEventArgs"/>
    /// so the view model can veto the close; <c>ClosedCommand</c> is for clean-up.
    /// </summary>
    public static class WindowBehavior
    {
        public static readonly DependencyProperty ClosingCommandProperty = DependencyProperty.RegisterAttached(
            "ClosingCommand", typeof(ICommand), typeof(WindowBehavior), new PropertyMetadata(null, OnClosingCommandChanged));

        public static readonly DependencyProperty ClosedCommandProperty = DependencyProperty.RegisterAttached(
            "ClosedCommand", typeof(ICommand), typeof(WindowBehavior), new PropertyMetadata(null, OnClosedCommandChanged));

        public static ICommand? GetClosingCommand(DependencyObject d)
        {
            return (ICommand?)d.GetValue(ClosingCommandProperty);
        }

        public static void SetClosingCommand(DependencyObject d, ICommand? value)
        {
            d.SetValue(ClosingCommandProperty, value);
        }

        public static ICommand? GetClosedCommand(DependencyObject d)
        {
            return (ICommand?)d.GetValue(ClosedCommandProperty);
        }

        public static void SetClosedCommand(DependencyObject d, ICommand? value)
        {
            d.SetValue(ClosedCommandProperty, value);
        }

        private static void OnClosingCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Window window)
                return;

            window.Closing -= OnClosing;

            if (e.NewValue != null)
                window.Closing += OnClosing;
        }

        private static void OnClosedCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Window window)
                return;

            window.Closed -= OnClosed;

            if (e.NewValue != null)
                window.Closed += OnClosed;
        }

        private static void OnClosing(object? sender, CancelEventArgs e)
        {
            var command = GetClosingCommand((Window)sender!);

            if (command != null && command.CanExecute(e))
                command.Execute(e);
        }

        private static void OnClosed(object? sender, System.EventArgs e)
        {
            var command = GetClosedCommand((Window)sender!);

            if (command != null && command.CanExecute(null))
                command.Execute(null);
        }
    }
}
