using SftpViewer.MVVM;

namespace SftpViewer.ViewModels
{
    /// <summary>What the status bar shows: busy state, the latest message and the item count.</summary>
    public class StatusViewModel : ViewModelBase
    {
        #region " background variables "
        private string _message = "Disconnected. Enter connection details and click Connect.";
        private bool _isError;
        private bool _isBusy;
        private bool _canCancel;
        private string _itemCountText = "";
        #endregion

        public string Message
        {
            get { return _message; }
            set
            {
                if (value == _message) return;
                _message = value;
                OnPropertyChanged();
            }
        }

        public bool IsError
        {
            get { return _isError; }
            set
            {
                if (value == _isError) return;
                _isError = value;
                OnPropertyChanged();
            }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                if (value == _isBusy) return;
                _isBusy = value;
                OnPropertyChanged();
            }
        }

        public bool CanCancel
        {
            get { return _canCancel; }
            set
            {
                if (value == _canCancel) return;
                _canCancel = value;
                OnPropertyChanged();
            }
        }

        public string ItemCountText
        {
            get { return _itemCountText; }
            set
            {
                if (value == _itemCountText) return;
                _itemCountText = value;
                OnPropertyChanged();
            }
        }

        public void SetMessage(string message)
        {
            Message = message;
            IsError = false;
        }

        public void SetError(string message)
        {
            Message = message;
            IsError = true;
        }
    }
}
