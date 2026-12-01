using MatPlotLibNet;

// The squares of 0 to 6, drawn once and saved twice. The file name says the format.
double[] x = [0, 1, 2, 3, 4, 5, 6];
double[] y = [0, 1, 4, 9, 16, 25, 36];

var chart = Plt.Create().WithTitle("Squares").Plot(x, y);

chart.Save("chart.svg");
chart.Save("chart.png");

Console.WriteLine("Wrote chart.svg and chart.png next to the program.");
