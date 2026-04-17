namespace IndustrialProcessingSystem;

public enum JobType
{
    Prime,
    IO
}

public class Job
{
    public Guid Id { get; set; }
    public JobType Type { get; set; }
    public string Payload { get; set; } = string.Empty;
    public int Priority { get; set; } 

    public Job() { }

    public Job(JobType type, string payload, int priority)
    {
        Id = Guid.NewGuid();
        Type = type;
        Payload = payload;
        Priority = priority;
    }
}
