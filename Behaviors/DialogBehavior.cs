using System.Windows;

namespace SftpViewer.Behaviors
{
    /// <summary>Lets a view model close a modal <see cref="Window"/> with a result.</summary>
    public static class DialogBehavior
    {
        public static readonly DependencyProperty DialogResultProperty = DependencyProperty.RegisterAttached(
            "DialogResult", typeof(bool?), typeof(DialogBehavior), new PropertyMetadata(null, OnDialogResultChanged));

        public static bool? GetDialogResult(DependencyObject d)
        {
            return (bool?)d.GetValue(DialogResultProperty);
        }

        public static void SetDialogResult(DependencyObject d, bool? value)
        {
            d.SetValue(DialogResultProperty, value);
        }

        private static void OnDialogResultChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is Window window && e.NewValue is bool result)
                window.DialogResult = result;
        }
    }
}
