using System.Windows;
using Ninject;
using SftpViewer.Models;
using SftpViewer.Services;
using SftpViewer.ViewModels;

namespace SftpViewer
{
    public partial class App
    {
        private readonly StandardKernel _kernel = new StandardKernel();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _kernel.Bind<ISftpService>().To<SftpService>().InSingletonScope();
            _kernel.Bind<IDialogService>().To<DialogService>().InSingletonScope();
            _kernel.Bind<ConnectionViewModel>().ToSelf().InSingletonScope();
            _kernel.Bind<StatusViewModel>().ToSelf().InSingletonScope();
            _kernel.Bind<NavigationHistory>().ToSelf().InSingletonScope();

            Start();
        }

        private void Start()
        {
            MainWindow = _kernel.Get<MainWindow>();

            MainWindow.Show();
            MainWindow.Focus();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _kernel.Dispose();

            base.OnExit(e);
        }
    }
}
