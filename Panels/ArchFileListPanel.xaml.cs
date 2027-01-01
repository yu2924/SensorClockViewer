using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using SensorClockViewer.Services;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;

namespace SensorClockViewer.Panels
{
	public sealed partial class ArchFileListPanel : UserControl
	{
		// --------------------------------------------------------------------------------
		// properties
		public static readonly DependencyProperty IsOpeningItemProperty = DependencyProperty.Register("IsOpeningItem", typeof(bool), typeof(ArchFileListPanel), new PropertyMetadata(false));
		public bool IsOpeningItem
		{
			get { return (bool)GetValue(IsOpeningItemProperty); }
			set { SetValue(IsOpeningItemProperty, value); }
		}
		public static readonly DependencyProperty IsSelectedOneProperty = DependencyProperty.Register("IsSelectedOne", typeof(bool), typeof(ArchFileListPanel), new PropertyMetadata(false));
		public bool IsSelectedOne
		{
			get { return (bool)GetValue(IsSelectedOneProperty); }
			set { SetValue(IsSelectedOneProperty, value); }
		}
		public static readonly DependencyProperty IsSelectedAnyProperty = DependencyProperty.Register("IsSelectedAny", typeof(bool), typeof(ArchFileListPanel), new PropertyMetadata(false));
		public bool IsSelectedAny
		{
			get { return (bool)GetValue(IsSelectedAnyProperty); }
			set { SetValue(IsSelectedAnyProperty, value); }
		}
		public static readonly DependencyProperty FilenameSortIconProperty = DependencyProperty.Register("FilenameSortIcon", typeof(string), typeof(ArchFileListPanel), new PropertyMetadata(string.Empty));
		public string FilenameSortIcon
		{
			get { return (string)GetValue(FilenameSortIconProperty); }
			set { SetValue(FilenameSortIconProperty, value); }
		}
		public static readonly DependencyProperty TimestampSortIconProperty = DependencyProperty.Register("TimestampSortIcon", typeof(string), typeof(ArchFileListPanel), new PropertyMetadata(string.Empty));
		public string TimestampSortIcon
		{
			get { return (string)GetValue(TimestampSortIconProperty); }
			set { SetValue(TimestampSortIconProperty, value); }
		}
		public FileListService ArchFileListService { get; } = ((App)Application.Current).ArchFileListService;
		private readonly FileListService fileListService = ((App)Application.Current).ArchFileListService;
		private readonly DbOperateService dbOperateService = ((App)Application.Current).ArchDbOperateService;
		// --------------------------------------------------------------------------------
		public ArchFileListPanel()
		{
			InitializeComponent();
			UpdateListviewHeaderVisual();
			UpdateIsOpeningItem();
			dbOperateService.PropertyChanged += (s, e) => OnDbOpPropertyChanged(s, e);
		}
		private void OnDbOpPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if((e.PropertyName == null) || (e.PropertyName == nameof(DbOperateService.DbFilePath)))
			{
				DispatcherQueue.TryEnqueue(() => UpdateIsOpeningItem());
			}
		}
		private void UpdateIsOpeningItem()
		{
			IsOpeningItem = dbOperateService.DbFilePath != null;
		}
		// --------------------------------------------------------------------------------
		// ui event handlers, listview header
		private void UpdateListviewHeaderVisual()
		{
			string glyph = fileListService.SortOrder switch
			{
				FileItem.SortDirection.Ascend => "\xe70e", // ChevronUp,
				FileItem.SortDirection.Descend => "\xe70d", // ChevronDown
				_ => string.Empty,
			};
			switch(fileListService.SortBy)
			{
				case FileItem.SortCriteria.FileName:
					FilenameSortIcon = glyph;
					TimestampSortIcon = string.Empty;
					break;
				case FileItem.SortCriteria.Timestamp:
					FilenameSortIcon = string.Empty;
					TimestampSortIcon = glyph;
					break;
			}
		}
		private void LvHdrFilename_PointerPressed(object sender, PointerRoutedEventArgs e)
		{
			if(e.GetCurrentPoint(this).Properties.IsRightButtonPressed) { return; }
			bool desc = fileListService.SortOrder == FileItem.SortDirection.Descend;
			desc = (fileListService.SortBy != FileItem.SortCriteria.FileName) ? false : !desc;
			fileListService.SortBy = FileItem.SortCriteria.FileName;
			fileListService.SortOrder = desc ? FileItem.SortDirection.Descend : FileItem.SortDirection.Ascend;
			UpdateListviewHeaderVisual();
		}
		private void LvHdrTimestamp_PointerPressed(object sender, PointerRoutedEventArgs e)
		{
			if(e.GetCurrentPoint(this).Properties.IsRightButtonPressed) { return; }
			bool desc = fileListService.SortOrder == FileItem.SortDirection.Descend;
			desc = (fileListService.SortBy != FileItem.SortCriteria.Timestamp) ? false : !desc;
			fileListService.SortBy = FileItem.SortCriteria.Timestamp;
			fileListService.SortOrder = desc ? FileItem.SortDirection.Descend : FileItem.SortDirection.Ascend;
			UpdateListviewHeaderVisual();
		}
		// --------------------------------------------------------------------------------
		// ui event handlers, listview items
		private void FileListItem_RightTapped(object sender, RightTappedRoutedEventArgs e)
		{
			if((sender is FrameworkElement fe) && (fe.DataContext is FileItem fi))
			{
				if(!FileListView.SelectedItems.Any(it => ((FileItem)it).Path == fi.Path)) { FileListView.SelectedItem = fi; }
			}
		}
		private void FileListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			var sel = FileListView.SelectedItems;
			IsSelectedOne = sel.Count == 1;
			IsSelectedAny = 0 < sel.Count;
		}
		private void CloseItem()
		{
			dbOperateService.CloseDbFile();
		}
		private void OpenItem(string path)
		{
			dbOperateService.OpenDbFile(path);
		}
		private async void DeleteItems(string[] paths)
		{
			StringBuilder fnlist = new();
			for(int c = Math.Min(3, paths.Length), i = 0; i < c; ++i)
			{
				if(0 < i) { fnlist.Append('\n'); }
				fnlist.Append(System.IO.Path.GetFileName(paths[i]));
			}
			if(3 < paths.Length) { fnlist.Append("..."); }
			var rconf = await MessageBoxes.ShowConfirmAsync(this, "Confirm", string.Format("Are you sure to delete the selected {0} file(s)?\n\n{1}", paths.Length, fnlist), "Delete");
			if(rconf != ContentDialogResult.Primary) { return; }
			if(paths.Contains(dbOperateService.DbFilePath)) { dbOperateService.CloseDbFile(); }
			Debug.Print("[ArchFileListPanel] DeleteItems numfiles={0}", paths.Length);
			bool r = true;
			try { foreach(var path in paths) { Debug.Print("[ArchFileListPanel] deleting... \"{0}\"", path); System.IO.File.Delete(path); } }
			catch(Exception e) { r = false; Debug.Print("[ArchFileListPanel] File.Delete() failed, {0}", e); }
			if(!r) { await MessageBoxes.ShowAsync(this, "Error", "Some error occured."); }
		}
		private async void FileListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
		{
			if(FileListView.SelectedItems.Count != 1) { return; }
			if(FileListView.SelectedItem is FileItem fi) { OpenItem(fi.Path); }
		}
		private void CloseListItem_Click(object sender, RoutedEventArgs e)
		{
			CloseItem();
		}
		private async void OpenListItem_Click(object sender, RoutedEventArgs e)
		{
			var targets = FileListView.SelectedItems.Select(item => ((FileItem)item).Path).ToArray();
			if((targets == null) || (targets.Length != 1)) { return; }
			OpenItem(targets.First());
		}
		private async void DeleteListItem_Click(object sender, RoutedEventArgs e)
		{
			var targets = FileListView.SelectedItems.Select(item => ((FileItem)item).Path).ToArray();
			if((targets == null) || (targets.Length <= 0)) { return; }
			DeleteItems(targets);
		}
	}
	// --------------------------------------------------------------------------------
	// converters
	public class DateTimeTolocalStringConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is DateTime dt) ? dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : string.Empty;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is string sv) ? DateTime.Parse(sv).ToUniversalTime() : new DateTime();
		}
	}
	public class SortKindToIntConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is FileItem.SortCriteria crit) ? (int)crit : 0;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is int iv) ? (FileItem.SortCriteria)Math.Max(0, iv) : FileItem.SortCriteria.FileName;
		}
	}
	public class SortDirectionToIntConverter : IValueConverter
	{
		public object Convert(object value, Type targettype, object parameter, string lang)
		{
			return (value is FileItem.SortDirection dir) ? (int)dir : 0;
		}
		public object ConvertBack(object value, Type targettype, object parameter, string lang)
		{
			return (value is int iv) ? (FileItem.SortDirection)Math.Max(0, iv) : FileItem.SortDirection.Ascend;
		}
	}
}
