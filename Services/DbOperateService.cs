using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SensorClockViewer.Models;

namespace SensorClockViewer.Services
{
	public class DbOperateService : IDisposable, INotifyPropertyChanged
	{
		public enum TaskResult { Failed, Canceled, Succeeded }
		// properties
		[Flags]
		public enum TaskFlags { Idle = 0, Sensor = 0x01, Weather = 0x02, Archive = 0x04 };
		public TaskFlags TaskStatus
		{
			get;
			private set { if(field != value) { field = value; FirePropertyChanged(nameof(TaskStatus)); } }
		} = TaskFlags.Idle;
		public double TaskProgress
		{
			get;
			private set { if(field != value) { field = value; FirePropertyChanged(nameof(TaskProgress)); } }
		} = 0;
		public string? DbFilePath { get => dbService?.FilePath; }
		public event PropertyChangedEventHandler? PropertyChanged;
		protected void FirePropertyChanged(string? propname)
		{
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propname));
		}
		// datachanges
		public class DataChangedEventArgs : EventArgs
		{
			public TaskFlags TaskChanged { get; set; }
			public DataChangedEventArgs(TaskFlags tf) { TaskChanged = tf; }
		}
		public delegate void DataChangedEventHandler(object? sender, DataChangedEventArgs e);
		public event DataChangedEventHandler? DataChanged;
		protected void FireDataChanged(TaskFlags flags)
		{
			DataChanged?.Invoke(this, new DataChangedEventArgs(flags));
		}
		// internals
		private DatabaseService? dbService;
		private CancellationTokenSource? taskCts;
		// live db staff
		private readonly AppSettings? settings;
		private readonly ServerQueryService? serverQueryService;
		public bool IsLiveDb { get => (settings != null) && (serverQueryService != null); }
		// --------------------------------------------------------------------------------
		public DbOperateService(AppSettings? s)
		{
			if(s != null)
			{
				settings = s;
				serverQueryService = new();
			}
		}
		public void Dispose()
		{
			serverQueryService?.Dispose();
			dbService?.Dispose();
		}
		public bool OpenDbFile(string dbpath)
		{
			CloseDbFile(false);
			dbService = new(dbpath);
			try { dbService.InitializeDatabase(IsLiveDb); }
			catch { Debug.Print("[DbOperateService] InitializeDatabase() failed"); dbService.Dispose(); dbService = null; }
			if(dbService != null) { FireDataChanged(TaskFlags.Sensor | TaskFlags.Weather); }
			FirePropertyChanged(nameof(DbFilePath));
			return dbService != null;
		}
		public void CloseDbFile(bool notify = true)
		{
			if(dbService != null)
			{
				dbService.Dispose();
				dbService = null;
				if(notify)
				{
					FireDataChanged(TaskFlags.Sensor | TaskFlags.Weather);
					FirePropertyChanged(nameof(DbFilePath));
				}
			}
		}
		public void CancelAsyncTask()
		{
			taskCts?.Cancel();
		}
		// --------------------------------------------------------------------------------
		// fetch & store
		public async Task<TaskResult> FetchAllAsync()
		{
			if(!IsLiveDb) { Debug.Print("[DbOperateService] FetchAllAsync() invalid call context"); return TaskResult.Failed; }
			if((dbService == null) || (serverQueryService == null) || (settings == null)) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Sensor | TaskFlags.Weather;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				try
				{
					double stage = 0;
					Progress<double> progcomb = new(pos => TaskProgress = (stage + pos * 0.5));
					var sensorRecords = await serverQueryService.FetchSensorRecordsAsync(settings, null, null, taskCts.Token);
					await dbService.UpsertSensorRecordsAsync(sensorRecords, taskCts.Token, progcomb);
					stage += 0.5;
					var weatherRecords = await serverQueryService.FetchWeatherRecordsAsync(settings, null, null, taskCts.Token);
					await dbService.UpsertWeatherRecordsAsync(weatherRecords, taskCts.Token, progcomb);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] FetchAllAsync() failed"); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(TaskFlags.Sensor | TaskFlags.Weather);
			return r;
		}
		public async Task<TaskResult> FetchSensorAsync(DateTime? from = null, DateTime? to = null)
		{
			if(!IsLiveDb) { Debug.Print("[DbOperateService] FetchSensorAsync() invalid call context"); return TaskResult.Failed; }
			if((dbService == null) || (serverQueryService == null) || (settings == null)) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Sensor;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				try
				{
					Progress<double> prog = new(pos => TaskProgress = pos);
					long? tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : null;
					long? tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : null;
					var records = await serverQueryService.FetchSensorRecordsAsync(settings, tf, tt, taskCts.Token);
					await dbService.UpsertSensorRecordsAsync(records, taskCts.Token, prog);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] FetchSensorAsync() failed"); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(TaskFlags.Sensor);
			return r;
		}
		public async Task<TaskResult> FetchWeatherAsync(DateTime? from = null, DateTime? to = null)
		{
			if(!IsLiveDb) { Debug.Print("[DbOperateService] FetchWeatherAsync() invalid call context"); return TaskResult.Failed; }
			if((dbService == null) || (serverQueryService == null) || (settings == null)) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Weather;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				try
				{
					Progress<double> prog = new(pos => TaskProgress = pos);
					long? tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : null;
					long? tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : null;
					var records = await serverQueryService.FetchWeatherRecordsAsync(settings, tf, tt, taskCts.Token);
					await dbService.UpsertWeatherRecordsAsync(records, taskCts.Token, prog);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] FetchWeatherAsync() failed"); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(TaskFlags.Weather);
			return r;
		}
		// --------------------------------------------------------------------------------
		// delete
		public async Task<TaskResult> DeleteSensorRecordsAsync(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Sensor;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				try
				{
					Progress<double> prog = new(pos => TaskProgress = pos);
					long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
					long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
					await dbService.DeleteSensorRecordsAsync(tf, tt, taskCts.Token, prog);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] DeleteSensorRecordsAsync() failed"); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(TaskFlags.Sensor);
			return r;
		}
		public async Task<TaskResult> DeleteWeatherRecordsAsync(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Weather;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				try
				{
					Progress<double> prog = new(pos => TaskProgress = pos);
					long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
					long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
					await dbService.DeleteWeatherRecordsAsync(tf, tt, taskCts.Token, prog);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] DeleteWeatherRecordsAsync() failed"); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(TaskFlags.Weather);
			return r;
		}
		// --------------------------------------------------------------------------------
		// archive
		public async Task<TaskResult> CreateArchiveAsync(string archpath, DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = TaskFlags.Archive;
			TaskProgress = -1;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				string dir = System.IO.Path.GetDirectoryName(archpath) ?? System.IO.Directory.GetCurrentDirectory();
				string tmppath = System.IO.Path.Combine(dir, $"{Guid.NewGuid()}.tmp");
				try
				{
					Progress<double> prog = new(pos => TaskProgress = pos);
					if(System.IO.File.Exists(tmppath)) { System.IO.File.Delete(tmppath); }
					using DatabaseService archdbs = new DatabaseService(tmppath);
					archdbs.InitializeDatabase(true);
					long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
					long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
					await dbService.CreateArchiveAsync(archdbs, tf, tt, taskCts.Token, prog);
					r = TaskResult.Succeeded;
				}
				catch(OperationCanceledException) { r = TaskResult.Canceled; }
				catch { Debug.Print("[DbOperateService] CreateArchiveAsync() failed"); }
				try
				{
					if(r == TaskResult.Succeeded)
					{
						if(System.IO.File.Exists(archpath)) { System.IO.File.Delete(archpath); }
						System.IO.File.Move(tmppath, archpath);
					}
					else
					{
						if(System.IO.File.Exists(tmppath)) { System.IO.File.Delete(tmppath); }
					}
				}
				catch(Exception e) { r = TaskResult.Failed; Debug.Print("[DbOperateService] file operation failed, {0}", e.Message); }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			return r;
		}
		// --------------------------------------------------------------------------------
		// get
		public IEnumerable<SensorRecord>? GetSensorRecords(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return null; }
			long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
			long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
			try { return dbService.GetSensorRecords(tf, tt); }
			catch { return null; }
		}
		public IEnumerable<WeatherRecord>? GetWeatherRecords(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return null; }
			long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
			long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
			try { return dbService.GetWeatherRecords(tf, tt); }
			catch { return null; }
		}
		public Tuple<DateTime, DateTime>? GetSensorRange(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return null; }
			long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
			long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
			try
			{
				var rng = dbService.GetSensorRange(tf, tt);
				DateTime dtf = (rng != null) ? DateTimeOffset.FromUnixTimeSeconds(rng.Item1).DateTime : DateTime.MinValue;
				DateTime dtt = (rng != null) ? DateTimeOffset.FromUnixTimeSeconds(rng.Item2).DateTime : DateTime.MinValue;
				return new(dtf, dtt);
			}
			catch { return null; }
		}
		public Tuple<DateTime, DateTime>? GetWeatherRange(DateTime? from = null, DateTime? to = null)
		{
			if(dbService == null) { return null; }
			long tf = (from != null) ? new DateTimeOffset(DateTime.SpecifyKind(from.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : 0;
			long tt = (to != null) ? new DateTimeOffset(DateTime.SpecifyKind(to.Value, DateTimeKind.Utc)).ToUnixTimeSeconds() : long.MaxValue;
			try
			{
				var rng = dbService.GetWeatherRange(tf, tt);
				DateTime dtf = (rng != null) ? DateTimeOffset.FromUnixTimeSeconds(rng.Item1).DateTime : DateTime.MinValue;
				DateTime dtt = (rng != null) ? DateTimeOffset.FromUnixTimeSeconds(rng.Item2).DateTime : DateTime.MinValue;
				return new(dtf, dtt);
			}
			catch { return null; }
		}
		// --------------------------------------------------------------------------------
		// dummy task for testing GUI behavior
#if TEST_ASYNCTASK
		public async Task<TaskResult> DebugDummyTaskAsync(TaskFlags tf)
		{
			if(dbService == null) { return TaskResult.Failed; }
			if(TaskStatus != TaskFlags.Idle) { return TaskResult.Failed; }
			TaskStatus = tf;
			TaskResult r = TaskResult.Failed;
			using(taskCts = new CancellationTokenSource())
			{
				TaskProgress = -1;
				var ct = taskCts.Token;
				Debug.Print("[DbOperateService] DebugDummyTask begin");
				for(int i = 1; i <= 10; ++i)
				{
					try { await Task.Delay(TimeSpan.FromSeconds(1), ct); TaskProgress = i * 0.1; Debug.Print("[DbOperateService] DebugDummyTask count={0}", i); }
					catch(OperationCanceledException) { r = TaskResult.Canceled; break; }
				}
				Debug.Print("[DbOperateService] DebugDummyTask end");
				if(r != TaskResult.Canceled) { r = TaskResult.Succeeded; }
			}
			taskCts = null;
			TaskStatus = TaskFlags.Idle;
			FireDataChanged(tf);
			return r;
		}
#endif
	}
}
