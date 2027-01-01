using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using SensorClockViewer.Services;
using System;
using System.Diagnostics;
using System.IO;

namespace SensorClockViewer
{
	public partial class App : Application
	{
		private string userDataDirectory = AppInfo.DefaultUserDataDirectory;
		private string LiveDbPath { get => System.IO.Path.Combine(userDataDirectory, "live.db"); }
		private string ArchiveDirectory { get => System.IO.Path.Combine(userDataDirectory, "Archives"); }
		public AppSettings Settings { get; }
		public DbOperateService LiveDbOperateService { get; }
		public FetchScheduler LiveDbFetchScheduler { get; }
		public DbOperateService ArchDbOperateService { get; }
		public FileListService ArchFileListService { get; }
		public Window? MainWindow { get; private set; }
		public App()
		{
			InitializeComponent();
			Settings = new AppSettings(System.IO.Path.Combine(AppInfo.UserProfileDirectory, "settings.json"));
			userDataDirectory = Settings.DataFolder;
			Debug.Print("[App] construst UserDataDirectory={0}", userDataDirectory);
			System.IO.Directory.CreateDirectory(userDataDirectory);
			System.IO.Directory.CreateDirectory(ArchiveDirectory);
			LiveDbOperateService = new DbOperateService(Settings);
			LiveDbFetchScheduler = new FetchScheduler(LiveDbOperateService);
			ArchDbOperateService = new DbOperateService(null);
			ArchFileListService = new FileListService();
			Settings.PropertyChanged += (s, e) =>
			{
				if((e.PropertyName == null) || (e.PropertyName == nameof(AppSettings.FetchIntervalSeconds)) || (e.PropertyName == nameof(AppSettings.IsAutoFetchEnabled)))
				{
					LiveDbFetchScheduler.ApplySettings(Settings);
				}
				if((e.PropertyName == null) || (e.PropertyName == nameof(AppSettings.DataFolder)))
				{
					OnDataFolderDidChange();
				}
			};
		}
		protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
		{
			MainWindow = new AppMainWindow();
			if(MainWindow.Content is FrameworkElement fe) { fe.Loaded += (s, e) => OnMainWindowContentLoaded(); }
			MainWindow.Closed += (s, e) => OnMainWindowClosed();
			MainWindow.Activate();
			ArchFileListService.ActivateWatcher(MainWindow.DispatcherQueue, ArchiveDirectory, "*.db", false);
			LiveDbFetchScheduler.ApplySettings(Settings);
		}
		private async void OnMainWindowContentLoaded()
		{
			if(MainWindow == null) { return; }
			if(!LiveDbOperateService.OpenDbFile(LiveDbPath))
			{
				var r = await MessageBoxes.ShowConfirmAsync(MainWindow.Content, "Error", "Failed to load the database.\nDo you want to recreate the database?", "Recreate");
				if(r != ContentDialogResult.Primary) { return; }
				LiveDbOperateService.CloseDbFile();
				if(System.IO.Path.Exists(LiveDbPath)) { try { System.IO.File.Delete(LiveDbPath); } catch { Debug.Print("[App] File.Delete() failed"); } }
				if(!LiveDbOperateService.OpenDbFile(LiveDbPath))
				{
					if(System.IO.Path.Exists(LiveDbPath)) { try { System.IO.File.Delete(LiveDbPath); } catch { Debug.Print("[App] File.Delete() failed"); } }
					await MessageBoxes.ShowAsync(MainWindow.Content, "Error", "Failed to recreate the database.\nPlease check the file system and restart.");
				}
			}
		}
		private void OnMainWindowClosed()
		{
			ArchFileListService.Dispose();
			ArchDbOperateService.Dispose();
			LiveDbFetchScheduler.Dispose();
			LiveDbOperateService.Dispose();
			Settings.Dispose();
		}
		private async void OnDataFolderDidChange()
		{
			if(MainWindow == null) { return; }
			if(userDataDirectory == Settings.DataFolder) { return; }
			// stop
			string? openarchrelpath = (ArchDbOperateService.DbFilePath != null) ? System.IO.Path.GetRelativePath(ArchiveDirectory, ArchDbOperateService.DbFilePath) : null;
			LiveDbOperateService.CloseDbFile();
			ArchDbOperateService.CloseDbFile();
			ArchFileListService.DeactivateWatcher();
			LiveDbFetchScheduler.Stop();
			// move
			string prevdir = userDataDirectory;
			string newdir = Settings.DataFolder;
			string prevlivedbpath = System.IO.Path.Combine(prevdir, "live.db");
			string newlivedbpath = System.IO.Path.Combine(newdir, "live.db");
			string prevarchdir = System.IO.Path.Combine(prevdir, "Archives");
			string newarchdir = System.IO.Path.Combine(newdir, "Archives");
			try
			{
				System.IO.Directory.CreateDirectory(newdir);
				System.IO.Directory.CreateDirectory(newarchdir);
				System.IO.File.Copy(prevlivedbpath, newlivedbpath, true);
				FileOp.CopyDirectory(prevarchdir, newarchdir, true);
				System.IO.File.Delete(prevlivedbpath);
				System.IO.Directory.Delete(prevarchdir, true);
			}
			catch
			{
				await MessageBoxes.ShowAsync(MainWindow.Content, "Error", "Failed to move the file or folder.");
				return;
			}
			// restart
			userDataDirectory = newdir;
			Debug.Print("[App] OnDataFolderDidChange UserDataDirectory={0}", userDataDirectory);
			LiveDbOperateService.OpenDbFile(LiveDbPath);
			if(openarchrelpath != null) { ArchDbOperateService.OpenDbFile(System.IO.Path.Combine(ArchiveDirectory, openarchrelpath)); }
			ArchFileListService.ActivateWatcher(MainWindow.DispatcherQueue, ArchiveDirectory, "*.db", false);
			LiveDbFetchScheduler.ApplySettings(Settings);
		}
	}
	// --------------------------------------------------------------------------------
	// helpers
	public static class FileOp
	{
		// cf. https://learn.microsoft.com/en-us/dotnet/standard/io/how-to-copy-directories
		public static void CopyDirectory(string sourceDir, string destinationDir, bool recursive)
		{
			// Get information about the source directory
			var dir = new DirectoryInfo(sourceDir);
			// Check if the source directory exists
			if(!dir.Exists)
				throw new DirectoryNotFoundException($"Source directory not found: {dir.FullName}");
			// Cache directories before we start copying
			DirectoryInfo[] dirs = dir.GetDirectories();
			// Create the destination directory
			Directory.CreateDirectory(destinationDir);
			// Get the files in the source directory and copy to the destination directory
			foreach(FileInfo file in dir.GetFiles())
			{
				string targetFilePath = Path.Combine(destinationDir, file.Name);
				file.CopyTo(targetFilePath);
			}
			// If recursive and copying subdirectories, recursively call this method
			if(recursive)
			{
				foreach(DirectoryInfo subDir in dirs)
				{
					string newDestinationDir = Path.Combine(destinationDir, subDir.Name);
					CopyDirectory(subDir.FullName, newDestinationDir, true);
				}
			}
		}
	}
	// --------------------------------------------------------------------------------
	// global converters
	public class InvBooleanConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? !bv : false;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? !bv : false;
		}
	}
	public class NullableBooleanConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? bv : false;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? bv : false;
		}
	}
	public class BooleanToVisibilityConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? (bv ? Visibility.Visible : Visibility.Collapsed) : Visibility.Visible;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is Visibility vv) ? (vv == Visibility.Visible) : false;
		}
	}
	public class InvBooleanToVisibilityConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is bool bv) ? (bv ? Visibility.Collapsed : Visibility.Visible) : Visibility.Visible;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is Visibility vv) ? (vv == Visibility.Collapsed) : false;
		}
	}
}
