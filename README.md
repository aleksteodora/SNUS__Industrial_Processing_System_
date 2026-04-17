# Industrial Processing System

A concurrent job processing service built in C# that simulates an industrial workload pipeline. Jobs are queued by priority, processed asynchronously by a pool of worker threads, and tracked through a lightweight event system.

The system accepts two kinds of jobs — CPU-bound prime number calculations and simulated I/O reads — and processes them in priority order. If a job takes longer than two seconds it is retried up to two more times before being permanently aborted. Every outcome is logged to a file, and a summary report is written to XML every minute.

The system reads its initial configuration from `SystemConfig.xml`:
`WorkerCount` controls both the number of background worker threads and the number of producer threads that submit random jobs during the run. `MaxQueueSize` is a hard cap — any job submitted when the queue is full is silently rejected.

## Project structure

```
IndustrialProcessingSystem/
├── Job.cs                  # Job model and JobType enum
├── JobHandle.cs            # Handle returned to the caller (wraps Task<int>)
├── JobEventArgs.cs         # Event argument classes
├── JobProcessors.cs        # Prime and IO processing logic
├── ProcessingSystem.cs     # Core service — queue, workers, events, retry
├── ReportManager.cs        # Periodic XML reports with 10-file rotation
├── SystemConfig.cs         # XML config loader
├── Program.cs              # Entry point and producer threads
└── SystemConfig.xml        # Runtime configuration
```

## How it works

**Submitting a job**

Calling `Submit(Job)` places the job in a thread-safe `SortedList` keyed by `(priority, sequence)`. Lower priority numbers come first. The method returns a `JobHandle` containing a `Task<int>` that the caller can await. If the queue is at capacity, or if a job with the same `Id` has already been seen, `Submit` returns null.

**Processing**

A pool of background worker threads waits on a `SemaphoreSlim`. When a job is enqueued, one thread is signalled and picks up the highest-priority item. Processing is handed off to `Task.Run` so the worker thread is free immediately.

**Timeout and retry**

Each job runs against a two-second deadline using `Task.WhenAny`. A timeout counts as a failure. The job is retried up to two additional times before being marked as aborted.

**Events**

`JobCompleted` and `JobFailed` are standard C# events. Both are subscribed to with lambda expressions in the constructor and write asynchronously to `job_log.txt` using a `SemaphoreSlim` as an async mutex.

**Reports**

A `System.Timers.Timer` fires every 60 seconds and writes a LINQ-aggregated XML report — completed count, average execution time, and failure count grouped by job type. Reports rotate across ten fixed filenames (`report_00.xml` through `report_09.xml`), with the oldest overwritten when the cycle repeats.

## Output files

Both files are written next to the executable in `bin/Debug/net8.0/`.

| File | Content |
|---|---|
| `job_log.txt` | One line per event: timestamp, status, job ID, result |
| `Reports/report_NN.xml` | Aggregated stats per job type, rotates every ten reports |
