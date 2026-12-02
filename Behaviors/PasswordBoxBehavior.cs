using System.Windows;
using System.Windows.Controls;

namespace SftpViewer.Behaviors
{
    /// <summary>
    /// Lets a <see cref="PasswordBox"/> take part in two-way binding.
    /// </summary>
    /// <remarks>
    /// WPF does not invoke a property-changed callback when the new value equals the
    /// registered default. Hooking <c>PasswordChanged</c> from <see cref="BoundPasswordProperty"/>
    /// therefore never runs when both the dependency property and the view model start as
    /// <c>""</c>, which is why a typed password never reached the view model. Set
    /// <c>BindPassword="True"</c> to subscribe the event independently of the bound value.
    /// </remarks>
    public static class PasswordBoxBehavior
    {
        public static readonly DependencyProperty BindPasswordProperty = DependencyProperty.RegisterAttached(
            "BindPassword", typeof(bool), typeof(PasswordBoxBehavior),
            new PropertyMetadata(false, OnBindPasswordChanged));

        public static readonly DependencyProperty BoundPasswordProperty = DependencyProperty.RegisterAttached(
            "BoundPassword", typeof(string), typeof(PasswordBoxBehavior),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundPasswordChanged));

        private static readonly DependencyProperty IsUpdatingProperty = DependencyProperty.RegisterAttached(
            "IsUpdating", typeof(bool), typeof(PasswordBoxBehavior));

        public static bool GetBindPassword(DependencyObject d)
        {
            return (bool)d.GetValue(BindPasswordProperty);
        }

        public static void SetBindPassword(DependencyObject d, bool value)
        {
            d.SetValue(BindPasswordProperty, value);
        }

        public static string GetBoundPassword(DependencyObject d)
        {
            return (string)d.GetValue(BoundPasswordProperty);
        }

        public static void SetBoundPassword(DependencyObject d, string value)
        {
            d.SetValue(BoundPasswordProperty, value);
        }

        private static void OnBindPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not PasswordBox box)
                return;

            box.PasswordChanged -= OnPasswordChanged;

            if ((bool)e.NewValue)
                box.PasswordChanged += OnPasswordChanged;
        }

        private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not PasswordBox box)
                return;

            if ((bool)box.GetValue(IsUpdatingProperty))
                return;

            var password = (string?)e.NewValue ?? string.Empty;
            if (box.Password != password)
                box.Password = password;
        }

        private static void OnPasswordChanged(object sender, RoutedEventArgs e)
        {
            var box = (PasswordBox)sender;

            box.SetValue(IsUpdatingProperty, true);
            SetBoundPassword(box, box.Password);
            box.SetValue(IsUpdatingProperty, false);
        }
    }
}
