using System.Xml.Linq;

namespace IndustrialProcessingSystem;

public class SystemConfig
{
    public int WorkerCount { get; set; }
    public int MaxQueueSize { get; set; }
    public List<Job> InitialJobs { get; set; } = new();

    public static SystemConfig LoadFromXml(string filePath)
    {
        var doc = XDocument.Load(filePath);
        var root = doc.Root!;

        var config = new SystemConfig
        {
            WorkerCount = int.Parse(root.Element("WorkerCount")!.Value),
            MaxQueueSize = int.Parse(root.Element("MaxQueueSize")!.Value)
        };

        var jobs = root.Element("Jobs")?.Elements("Job") ?? Enumerable.Empty<XElement>();
        foreach (var jobEl in jobs)
        {
            var typeStr = jobEl.Attribute("Type")!.Value;
            var payload = jobEl.Attribute("Payload")!.Value;
            var priority = int.Parse(jobEl.Attribute("Priority")!.Value);
            var jobType = Enum.Parse<JobType>(typeStr);

            config.InitialJobs.Add(new Job
            {
                Id = Guid.NewGuid(),
                Type = jobType,
                Payload = payload,
                Priority = priority
            });
        }

        return config;
    }
}
