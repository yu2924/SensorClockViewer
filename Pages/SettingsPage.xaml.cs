using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;

namespace SensorClockViewer.Pages
{
	public sealed partial class SettingsPage : Page
	{
		public AppSettings Settings { get => ((App)Application.Current).Settings; }
		public string AppName { get; } = AppInfo.AppName;
		public string AppVersion { get; } = AppInfo.AppVersion;
		public string CompanyName { get; } = AppInfo.CompanyName;
		public string Copyright { get; } = AppInfo.Copyright;
		public SettingsPage()
		{
			InitializeComponent();
		}
		private async void DataFolderButton_Click(object sender, RoutedEventArgs e)
		{
			var app = (App)App.Current;
			if(app.MainWindow == null) { Debug.Print("ERROR: MainWindow is null"); return; }
			var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(app.MainWindow.AppWindow.Id)
			{
				Title = $"DataFolder - {AppName}",
				SuggestedFolder = Settings.DataFolder,
				CommitButtonText = "Change",
			};
			var rdlg = await picker.PickSingleFolderAsync();
			if((rdlg is not null) && (Settings.DataFolder != rdlg.Path))
			{
				var attr = System.IO.File.GetAttributes(rdlg.Path);
				if(attr.HasFlag(System.IO.FileAttributes.ReadOnly))
				{
					await MessageBoxes.ShowAsync(app.MainWindow.Content, "Error", "The selected folder is read-only.");
					return;
				}
				Settings.DataFolder = rdlg.Path;
			}
		}
	}
}
