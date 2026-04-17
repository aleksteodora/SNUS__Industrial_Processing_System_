using System.Xml.Linq;

namespace IndustrialProcessingSystem;

public class ReportManager
{
    private readonly string _reportDir;
    private int _reportIndex = 0;          
    private const int MaxReports = 10;

    public ReportManager(string reportDir = "Reports")
    {
        _reportDir = reportDir;
        Directory.CreateDirectory(_reportDir);
    }

    public void WriteReport(IEnumerable<JobRecord> records)
    {
        try
        {
            var list = records.ToList();

            var byType = list
                .GroupBy(r => r.Type)
                .Select(g => new
                {
                    Type = g.Key,
                    Completed = g.Count(r => r.Status == "COMPLETED"),
                    Failed = g.Count(r => r.Status != "COMPLETED"),
                    AvgMs = g.Where(r => r.Status == "COMPLETED")
                               .Select(r => r.DurationMs)
                               .DefaultIfEmpty(0)
                               .Average()
                })
                .OrderBy(x => x.Type.ToString())
                .ToList();

            var doc = new XDocument(
                new XDeclaration("1.0", "utf-8", null),
                new XElement("Report",
                    new XAttribute("Generated", DateTime.Now.ToString("o")),
                    byType.Select(b =>
                        new XElement("JobType",
                            new XAttribute("Type", b.Type),
                            new XElement("Completed", b.Completed),
                            new XElement("Failed", b.Failed),
                            new XElement("AvgExecutionMs", Math.Round(b.AvgMs, 2))
                        )
                    )
                )
            );

            
            int slot = _reportIndex % MaxReports;
            _reportIndex++;
            string fileName = Path.Combine(_reportDir, $"report_{slot:D2}.xml");
            doc.Save(fileName);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ReportManager] Greska pri pisanju izvestaja: {ex.Message}");
        }
    }
}

public class JobRecord
{
    public Guid JobId { get; set; }
    public JobType Type { get; set; }
    public string Status { get; set; } = "COMPLETED"; 
    public int Result { get; set; }
    public double DurationMs { get; set; }
    public DateTime Timestamp { get; set; }
}
