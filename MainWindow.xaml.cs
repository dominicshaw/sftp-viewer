using SftpViewer.ViewModels;

namespace SftpViewer
{
    public partial class MainWindow
    {
        public MainWindow(MainViewModel model)
        {
            InitializeComponent();

            DataContext = model;
        }
    }
}
