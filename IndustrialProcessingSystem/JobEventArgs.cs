namespace IndustrialProcessingSystem;

public class JobCompletedEventArgs : EventArgs
{
    public Job Job { get; }
    public int Result { get; }
    public TimeSpan Duration { get; }

    public JobCompletedEventArgs(Job job, int result, TimeSpan duration)
    {
        Job = job;
        Result = result;
        Duration = duration;
    }
}

public class JobFailedEventArgs : EventArgs
{
    public Job Job { get; }
    public Exception Exception { get; }
    public int AttemptNumber { get; }
    public bool IsAborted { get; }

    public JobFailedEventArgs(Job job, Exception exception, int attemptNumber, bool isAborted = false)
    {
        Job = job;
        Exception = exception;
        AttemptNumber = attemptNumber;
        IsAborted = isAborted;
    }
}
