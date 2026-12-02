using System.Windows.Input;
using SftpViewer.MVVM;

namespace SftpViewer.ViewModels
{
    public class InputDialogViewModel : ViewModelBase
    {
        #region " background variables "
        private string _text;
        private bool? _dialogResult;
        #endregion

        public InputDialogViewModel(string title, string prompt, string defaultValue)
        {
            Title = title;
            Prompt = prompt;
            _text = defaultValue ?? "";

            OkCommand = new DelegateCommand(() => DialogResult = true);
            CancelCommand = new DelegateCommand(() => DialogResult = false);
        }

        public string Title { get; }

        public string Prompt { get; }

        public ICommand OkCommand { get; }
        public ICommand CancelCommand { get; }

        public string Text
        {
            get { return _text; }
            set
            {
                if (value == _text) return;
                _text = value;
                OnPropertyChanged();
            }
        }

        /// <summary>The entered text with surrounding whitespace removed.</summary>
        public string Value => Text.Trim();

        public bool? DialogResult
        {
            get { return _dialogResult; }
            private set
            {
                if (value == _dialogResult) return;
                _dialogResult = value;
                OnPropertyChanged();
            }
        }
    }
}
