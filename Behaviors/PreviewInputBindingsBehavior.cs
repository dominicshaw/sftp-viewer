using System.Windows;
using System.Windows.Input;

namespace SftpViewer.Behaviors
{
    /// <summary>
    /// Makes an element's <c>InputBindings</c> fire from <c>PreviewKeyDown</c>, ahead of the control's
    /// own key handling. Controls such as <c>DataGrid</c> swallow Enter and the arrow keys before
    /// ordinary key bindings are consulted.
    /// </summary>
    public static class PreviewInputBindingsBehavior
    {
        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
            "IsEnabled", typeof(bool), typeof(PreviewInputBindingsBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject d)
        {
            return (bool)d.GetValue(IsEnabledProperty);
        }

        public static void SetIsEnabled(DependencyObject d, bool value)
        {
            d.SetValue(IsEnabledProperty, value);
        }

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not UIElement element)
                return;

            element.PreviewKeyDown -= OnPreviewKeyDown;

            if ((bool)e.NewValue)
                element.PreviewKeyDown += OnPreviewKeyDown;
        }

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            var element = (UIElement)sender;

            foreach (InputBinding binding in element.InputBindings)
            {
                if (binding is not KeyBinding || binding.Gesture == null || !binding.Gesture.Matches(element, e))
                    continue;

                e.Handled = true;

                var command = binding.Command;
                if (command != null && command.CanExecute(binding.CommandParameter))
                    command.Execute(binding.CommandParameter);

                return;
            }
        }
    }
}
