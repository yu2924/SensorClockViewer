using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.Text.Json;

namespace SensorClockViewer.Pages
{
	public sealed partial class SettingsPage : Page
	{
		public AppSettings Settings { get => ((App)Application.Current).Settings; }
		public LicenseItem AppVersion { get; } = new LicenseItem
		{
			Title = AppInfo.AppName,
			Version = AppInfo.AppVersion,
			Author = AppInfo.CompanyName,
			LicenseType = AppInfo.Copyright,
			ProjectUrl = AppInfo.RepositoryUrl,
		};
		public SettingsPage()
		{
			InitializeComponent();
			if(Properties.Resources.ResourceManager.GetObject("licenses") is string json)
			{
				var items = JsonSerializer.Deserialize<LicenseItem[]>(json);
				if(items != null) { LicenseListView.ItemsSource = items; }
			}
		}
		private async void DataFolderButton_Click(object sender, RoutedEventArgs e)
		{
			var app = (App)App.Current;
			if(app.MainWindow == null) { Debug.Print("[SettingsPage] MainWindow is null"); return; }
			var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(app.MainWindow.AppWindow.Id)
			{
				Title = $"DataFolder - {AppInfo.AppName}",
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
	public class LicenseItem
	{
		public string Title { get; set; } = "";
		public string Version { get; set; } = "";
		public string Author { get; set; } = "";
		public string LicenseType { get; set; } = "";
		public string LicenseUrl { get; set; } = "";
		public string ProjectUrl { get; set; } = "";
	}
}
