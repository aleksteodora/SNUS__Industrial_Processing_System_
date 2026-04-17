namespace IndustrialProcessingSystem;

public class JobHandle
{
    public Guid Id { get; set; }
    public Task<int> Result { get; set; } = Task.FromResult(0);

    public JobHandle(Guid id, Task<int> result)
    {
        Id = id;
        Result = result;
    }
}
