using System.Windows;
using System.Windows.Input;
using AscendancySGE.ViewModels;

namespace AscendancySGE.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainViewModel();
        DataContext = vm;

        CommandBindings.Add(new CommandBinding(ApplicationCommands.Open, (_, _) => vm.OpenCommand.Execute(null)));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, (_, _) =>
        {
            if (vm.SaveCommand.CanExecute(null))
                vm.SaveCommand.Execute(null);
        }));

        Loaded += (_, _) => vm.TryLoadDefault();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void ResetGalaxyView_Click(object sender, RoutedEventArgs e) => GalaxyViewport.ResetView();
}