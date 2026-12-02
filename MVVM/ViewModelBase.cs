using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SftpViewer.MVVM
{
    public abstract class ViewModelBase : INotifyPropertyChanged
    {
        #region " inpc "
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
