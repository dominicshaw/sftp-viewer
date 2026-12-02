using System.Windows;
using System.Windows.Controls;

namespace SftpViewer.Behaviors
{
    public static class FocusBehavior
    {
        /// <summary>Two-way: set to true from a view model to move focus to the element.</summary>
        // bool? with a null default so the first binding of false is a real change and
        // hooks Got/LostKeyboardFocus. A bool default of false is skipped by WPF when
        // the view model also starts as false, leaving focus tracking unsubscribed.
        public static readonly DependencyProperty IsFocusedProperty = DependencyProperty.RegisterAttached(
            "IsFocused", typeof(bool?), typeof(FocusBehavior),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnIsFocusedChanged));

        /// <summary>Focuses the element and selects its text once it has loaded.</summary>
        public static readonly DependencyProperty SelectAllOnLoadProperty = DependencyProperty.RegisterAttached(
            "SelectAllOnLoad", typeof(bool), typeof(FocusBehavior), new PropertyMetadata(false, OnSelectAllOnLoadChanged));

        public static bool GetIsFocused(DependencyObject d)
        {
            return (bool)(d.GetValue(IsFocusedProperty) ?? false);
        }

        public static void SetIsFocused(DependencyObject d, bool value)
        {
            d.SetValue(IsFocusedProperty, value);
        }

        public static bool GetSelectAllOnLoad(DependencyObject d)
        {
            return (bool)d.GetValue(SelectAllOnLoadProperty);
        }

        public static void SetSelectAllOnLoad(DependencyObject d, bool value)
        {
            d.SetValue(SelectAllOnLoadProperty, value);
        }

        private static void OnIsFocusedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not UIElement element)
                return;

            element.GotKeyboardFocus -= OnGotFocus;
            element.LostKeyboardFocus -= OnLostFocus;
            element.GotKeyboardFocus += OnGotFocus;
            element.LostKeyboardFocus += OnLostFocus;

            if (e.NewValue is true && !element.IsKeyboardFocusWithin)
                element.Dispatcher.BeginInvoke(new System.Action(() => element.Focus()));
        }

        private static void OnGotFocus(object sender, RoutedEventArgs e)
        {
            SetIsFocused((DependencyObject)sender, true);
        }

        private static void OnLostFocus(object sender, RoutedEventArgs e)
        {
            SetIsFocused((DependencyObject)sender, false);
        }

        private static void OnSelectAllOnLoadChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox box)
                return;

            box.Loaded -= OnTextBoxLoaded;

            if ((bool)e.NewValue)
                box.Loaded += OnTextBoxLoaded;
        }

        private static void OnTextBoxLoaded(object sender, RoutedEventArgs e)
        {
            var box = (TextBox)sender;

            box.Focus();
            box.SelectAll();
        }
    }
}
