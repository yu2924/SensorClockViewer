using System;
using System.Threading;
using System.Threading.Tasks;

namespace SensorClockViewer.Services
{
	public class FetchScheduler : IDisposable
	{
		private readonly DbOperateService dbOperateService;
		private CancellationTokenSource? autoFetchCts;
		private Task? autoFetchTask;
		public int FetchIntervalSeconds { get; set; } = 300;
		public bool IsRunning { get { return autoFetchTask != null; } }
		public FetchScheduler(DbOperateService dbs)
		{
			dbOperateService = dbs;
		}
		public void Dispose()
		{
			Stop();
		}
		public void ApplySettings(AppSettings settings)
		{
			Stop();
			FetchIntervalSeconds = settings.FetchIntervalSeconds;
			if(settings.IsAutoFetchEnabled) { Start(); }
		}
		public void Start()
		{
			Stop();
			// Debug.Print("[FetchScheduler] Start()");
			autoFetchCts = new CancellationTokenSource();
			autoFetchTask = RunAsync(autoFetchCts.Token);
		}
		public void Stop()
		{
			autoFetchCts?.Cancel();
			autoFetchCts?.Dispose();
			autoFetchCts = null;
			autoFetchTask = null;
			// Debug.Print("[FetchScheduler] AutoFetchStop");
		}
		private async Task RunAsync(CancellationToken ct)
		{
			while(!ct.IsCancellationRequested)
			{
				int interval = FetchIntervalSeconds;
				if(interval <= 0) { interval = 300; }
				try { await Task.Delay(TimeSpan.FromSeconds(interval), ct); }
				catch(OperationCanceledException) { break; }
				if(!ct.IsCancellationRequested)
				{
					// Debug.Print("[FetchScheduler] invokeTask");
					await dbOperateService.FetchAllAsync();
				}
			}
		}
	}
}
