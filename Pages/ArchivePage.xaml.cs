using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SensorClockViewer.Services;

namespace SensorClockViewer.Pages
{
	public sealed partial class ArchivePage : Page
	{
		private readonly DbOperateService dbOperateService = ((App)Application.Current).ArchDbOperateService;
		public ArchivePage()
		{
			InitializeComponent();
			ArchDbSensorTrimPanel.Selection = PlotArrayCtrl.SensorSelection;
			ArchDbWeatherTrimPanel.Selection = PlotArrayCtrl.WeatherSelection;
			Loaded += (s, e) => OnLoaded();
			dbOperateService.DataChanged += (s, e) => DispatcherQueue.TryEnqueue(() => RefreshPlot(e.TaskChanged));
			dbOperateService.PropertyChanged += (s, e) => { if((e.PropertyName == null) || (e.PropertyName == nameof(DbOperateService.DbFilePath))) { OnDbFilePathDidChange(); } };
		}
		private void OnLoaded()
		{
			SelectOpPane(0);
		}
		private void SelectOpPane(int i)
		{
			ArchFileListPanel?.Visibility = (i == 0) ? Visibility.Visible : Visibility.Collapsed;
			ArchDbTrimPanel?.Visibility = (i == 1) ? Visibility.Visible : Visibility.Collapsed;
			TabListView?.SelectedIndex = i;
		}
		private void RefreshPlot(DbOperateService.TaskFlags tf)
		{
			bool firsttime = PlotArrayCtrl.OverallPlotRange.IsEmpty;
			if((tf & DbOperateService.TaskFlags.Sensor) != 0) { PlotArrayCtrl.SetSensorData(dbOperateService.GetSensorRecords()); }
			if((tf & DbOperateService.TaskFlags.Weather) != 0) { PlotArrayCtrl.SetWeatherData(dbOperateService.GetWeatherRecords()); }
			if(firsttime) { PlotArrayCtrl.DefaultScaleAxes(); }
		}
		private void OnDbFilePathDidChange()
		{
			PlotArrayCtrl.SetSensorData(null);
			PlotArrayCtrl.SetWeatherData(null);
			RefreshPlot(DbOperateService.TaskFlags.Sensor | DbOperateService.TaskFlags.Weather);
			DispatcherQueue.TryEnqueue(() => PlotArrayCtrl.DefaultScaleAxes());
		}
		// --------------------------------------------------------------------------------
		// ui event handlers
		private void TabListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			SelectOpPane(TabListView.SelectedIndex);
		}
	}
}
