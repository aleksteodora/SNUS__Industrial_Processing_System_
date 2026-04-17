using System.Collections.Concurrent;

namespace IndustrialProcessingSystem;

public class ProcessingSystem : IDisposable
{
  
    public event EventHandler<JobCompletedEventArgs>? JobCompleted;
    public event EventHandler<JobFailedEventArgs>? JobFailed;

    private readonly int _maxQueueSize;
    private readonly int _workerCount;

    
    private readonly SortedList<(int priority, long seq), (Job job, TaskCompletionSource<int> tcs)> _queue;
    private long _sequence = 0;                        
    private readonly object _queueLock = new();

    private readonly ConcurrentDictionary<Guid, bool> _seenIds = new();  
    private readonly ConcurrentDictionary<Guid, Job> _allJobs = new();    

    private readonly List<Thread> _workers = new();
    private volatile bool _stopping = false;
    private readonly SemaphoreSlim _workAvailable = new(0);               

    
    private readonly string _logFile = "job_log.txt";
    private readonly SemaphoreSlim _logSem = new(1, 1);

    
    private readonly ReportManager _reportManager;
    private readonly ConcurrentBag<JobRecord> _records = new();
    private readonly System.Timers.Timer _reportTimer;

    
    public ProcessingSystem(int workerCount, int maxQueueSize)
    {
        _workerCount = workerCount;
        _maxQueueSize = maxQueueSize;
        _queue = new SortedList<(int, long), (Job, TaskCompletionSource<int>)>();
        _reportManager = new ReportManager();

        JobCompleted += async (sender, e) =>
        {
            await LogAsync($"[{e.Job.Type}] COMPLETED {e.Job.Id}, Result={e.Result}");
        };

        JobFailed += async (sender, e) =>
        {
            string status = e.IsAborted ? "ABORTED" : $"FAILED(attempt {e.AttemptNumber})";
            await LogAsync($"[{e.Job.Type}] {status} {e.Job.Id}, Error={e.Exception.Message}");
        };

        
        _reportTimer = new System.Timers.Timer(60_000);
        _reportTimer.Elapsed += (_, _) => _reportManager.WriteReport(_records);
        _reportTimer.AutoReset = true;
        _reportTimer.Start();

        StartWorkers();
    }

    private void StartWorkers()
    {
        for (int i = 0; i < _workerCount; i++)
        {
            var t = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = $"Worker-{i + 1}"
            };
            _workers.Add(t);
            t.Start();
        }
    }

    private void WorkerLoop()
    {
        while (!_stopping)
        {
            _workAvailable.Wait();
            if (_stopping) break;

            (Job job, TaskCompletionSource<int> tcs)? item = null;

            lock (_queueLock)
            {
                if (_queue.Count > 0)
                {
                    var first = _queue.First();
                    item = first.Value;
                    _queue.RemoveAt(0);
                }
            }

            if (item == null) continue;

            _ = ExecuteWithRetryAsync(item.Value.job, item.Value.tcs);
        }
    }

    private async Task ExecuteWithRetryAsync(Job job, TaskCompletionSource<int> tcs)
    {
        const int maxAttempts = 3;
        const int timeoutMs = 2000;

        Exception? lastEx = null;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();

                // pokreni obradu
                Task<int> workTask = job.Type switch
                {
                    JobType.Prime => JobProcessors.ProcessPrime(job.Payload),
                    JobType.IO => JobProcessors.ProcessIO(job.Payload),
                    _ => throw new NotSupportedException($"Nepoznat tip: {job.Type}")
                };

                // timeout od 2 sekunde, fail
                var timeoutTask = Task.Delay(timeoutMs);
                var winner = await Task.WhenAny(workTask, timeoutTask);

                sw.Stop();

                if (winner == timeoutTask)
                    throw new TimeoutException($"Job {job.Id} premašio timeout od {timeoutMs}ms.");

                int result = await workTask;

                // uspesno
                _records.Add(new JobRecord
                {
                    JobId = job.Id,
                    Type = job.Type,
                    Status = "COMPLETED",
                    Result = result,
                    DurationMs = sw.Elapsed.TotalMilliseconds,
                    Timestamp = DateTime.Now
                });

                tcs.TrySetResult(result);
                JobCompleted?.Invoke(this, new JobCompletedEventArgs(job, result, sw.Elapsed));
                return;
            }
            catch (Exception ex)
            {
                lastEx = ex;
                JobFailed?.Invoke(this, new JobFailedEventArgs(job, ex, attempt, isAborted: false));

                if (attempt == maxAttempts)
                {
                    // treci neuspeh, ABORT
                    _records.Add(new JobRecord
                    {
                        JobId = job.Id,
                        Type = job.Type,
                        Status = "ABORTED",
                        Result = -1,
                        DurationMs = 0,
                        Timestamp = DateTime.Now
                    });
                    await LogAsync($"[{job.Type}] ABORT {job.Id}");
                    JobFailed?.Invoke(this, new JobFailedEventArgs(job, ex, attempt, isAborted: true));
                    tcs.TrySetException(ex);
                }
                // sacekaj pre retryja
                else
                {
                    await Task.Delay(100);
                }
            }
        }
    }

    public JobHandle? Submit(Job job)
    {
        // isti id ignorisi
        if (!_seenIds.TryAdd(job.Id, true))
            return null;

        _allJobs[job.Id] = job;

        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_queueLock)
        {
            if (_queue.Count >= _maxQueueSize)
                return null; // odbij red je pun

            long seq = Interlocked.Increment(ref _sequence);
            _queue.Add((job.Priority, seq), (job, tcs));
        }

        _workAvailable.Release(); // signal workeru
        return new JobHandle(job.Id, tcs.Task);
    }

   
    public IEnumerable<Job> GetTopJobs(int n)
    {
        lock (_queueLock)
        {
            return _queue.Values
                         .Take(n)
                         .Select(v => v.job)
                         .ToList(); 
        }
    }

    
    public Job? GetJob(Guid id)
    {
        _allJobs.TryGetValue(id, out var job);
        return job;
    }

   
    private async Task LogAsync(string message)
    {
        await _logSem.WaitAsync();
        try
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
            await File.AppendAllTextAsync(_logFile, line + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[LOG ERROR] {ex.Message}");
        }
        finally
        {
            _logSem.Release();
        }
    }

   
    public void Dispose()
    {
        _stopping = true;
        _reportTimer.Stop();
        _reportTimer.Dispose();

        // otpusti sve workere koji cekaju
        for (int i = 0; i < _workerCount; i++)
            _workAvailable.Release();

        // finalni izvestaj
        _reportManager.WriteReport(_records);
    }
}
