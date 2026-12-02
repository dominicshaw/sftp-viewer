using SftpViewer.Models;
using SftpViewer.MVVM;

namespace SftpViewer.ViewModels
{
    /// <summary>The host / port / username / password fields and their validation.</summary>
    public class ConnectionViewModel : ViewModelBase
    {
        #region " background variables "
        private string _host = "";
        private string _port = "22";
        private string _username = "";
        private string _password = "";
        private bool _isEditable = true;
        private bool _isHostFocused;
        private bool _isPortFocused;
        private bool _isUsernameFocused;
        private bool _isPasswordFocused;
        #endregion

        public string Host
        {
            get { return _host; }
            set
            {
                if (value == _host) return;
                _host = value;
                OnPropertyChanged();
            }
        }

        public string Port
        {
            get { return _port; }
            set
            {
                if (value == _port) return;
                _port = value;
                OnPropertyChanged();
            }
        }

        public string Username
        {
            get { return _username; }
            set
            {
                if (value == _username) return;
                _username = value;
                OnPropertyChanged();
            }
        }

        public string Password
        {
            get { return _password; }
            set
            {
                if (value == _password) return;
                _password = value;
                OnPropertyChanged();
            }
        }

        /// <summary>False while connected or busy, when the fields are locked.</summary>
        public bool IsEditable
        {
            get { return _isEditable; }
            set
            {
                if (value == _isEditable) return;
                _isEditable = value;
                OnPropertyChanged();
            }
        }

        #region " focus requests "
        public bool IsHostFocused
        {
            get { return _isHostFocused; }
            set
            {
                if (value == _isHostFocused) return;
                _isHostFocused = value;
                OnPropertyChanged();
            }
        }

        public bool IsPortFocused
        {
            get { return _isPortFocused; }
            set
            {
                if (value == _isPortFocused) return;
                _isPortFocused = value;
                OnPropertyChanged();
            }
        }

        public bool IsUsernameFocused
        {
            get { return _isUsernameFocused; }
            set
            {
                if (value == _isUsernameFocused) return;
                _isUsernameFocused = value;
                OnPropertyChanged();
            }
        }

        public bool IsPasswordFocused
        {
            get { return _isPasswordFocused; }
            set
            {
                if (value == _isPasswordFocused) return;
                _isPasswordFocused = value;
                OnPropertyChanged();
            }
        }
        #endregion

        /// <summary>
        /// Validates the fields. On failure returns null and sets <paramref name="error"/> and
        /// <paramref name="invalidField"/>; the caller reports the error, then calls <see cref="Focus"/>.
        /// </summary>
        public ConnectionDetails? Validate(out string error, out ConnectionField? invalidField)
        {
            invalidField = null;

            var host = Host.Trim();
            if (string.IsNullOrWhiteSpace(host))
            {
                error = "Please enter a host name or IP address.";
                invalidField = ConnectionField.Host;
                return null;
            }

            if (!int.TryParse(Port.Trim(), out var port) || port is < 1 or > 65535)
            {
                error = "Port must be a number between 1 and 65535.";
                invalidField = ConnectionField.Port;
                return null;
            }

            var username = Username.Trim();
            if (string.IsNullOrWhiteSpace(username))
            {
                error = "Please enter a username.";
                invalidField = ConnectionField.Username;
                return null;
            }

            if (string.IsNullOrEmpty(Password))
            {
                error = "Please enter a password.";
                invalidField = ConnectionField.Password;
                return null;
            }

            error = "";
            return new ConnectionDetails(host, port, username, Password);
        }

        public void Focus(ConnectionField field)
        {
            switch (field)
            {
                case ConnectionField.Host:
                    IsHostFocused = true;
                    break;
                case ConnectionField.Port:
                    IsPortFocused = true;
                    break;
                case ConnectionField.Username:
                    IsUsernameFocused = true;
                    break;
                case ConnectionField.Password:
                    IsPasswordFocused = true;
                    break;
            }
        }
    }

    public enum ConnectionField
    {
        Host,
        Port,
        Username,
        Password
    }
}
