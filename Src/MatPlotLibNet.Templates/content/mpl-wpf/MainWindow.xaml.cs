using System.Windows;
using MatPlotLibNet;

namespace MplWpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // The squares of 0 to 6. Give the control another figure and it draws that one.
        double[] x = [0, 1, 2, 3, 4, 5, 6];
        double[] y = [0, 1, 4, 9, 16, 25, 36];
        Chart.Figure = Plt.Create().WithTitle("Squares").Plot(x, y).Build();
    }
}
