using IndustrialProcessingSystem;


SystemConfig config;
try
{
    string configPath = "SystemConfig.xml";
    if (!File.Exists(configPath))
    {
        Console.WriteLine($"[ERROR] Konfiguracioni fajl '{configPath}' nije pronadjen!");
        return;
    }
    config = SystemConfig.LoadFromXml(configPath);
    Console.WriteLine($"[INIT] WorkerCount={config.WorkerCount}, MaxQueueSize={config.MaxQueueSize}");
}
catch (Exception ex)
{
    Console.WriteLine($"[FATAL] Greska pri ucitavanju konfiguracije: {ex.Message}");
    return;
}


using var system = new ProcessingSystem(config.WorkerCount, config.MaxQueueSize);


Console.WriteLine("[INIT] Dodajem inicijalne poslove iz XML...");
var initialHandles = new List<JobHandle>();

foreach (var job in config.InitialJobs)
{
    try
    {
        var handle = system.Submit(job);
        if (handle != null)
        {
            initialHandles.Add(handle);
            Console.WriteLine($"[SUBMIT] {job.Type} | Priority={job.Priority} | Id={job.Id}");
        }
        else
        {
            Console.WriteLine($"[REJECTED] Red je pun ili duplikat: {job.Id}");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[ERROR] Submit greška: {ex.Message}");
    }
}


int producerCount = config.WorkerCount; 
var producerThreads = new List<Thread>();
var cts = new CancellationTokenSource();
var rng = new Random();

for (int i = 0; i < producerCount; i++)
{
    int threadId = i;
    var t = new Thread(() =>
    {
        Console.WriteLine($"[PRODUCER-{threadId}] Pokrenut.");

        while (!cts.Token.IsCancellationRequested)
        {
            try
            {
                
                Thread.Sleep(rng.Next(200, 1500));

                var type = rng.Next(2) == 0 ? JobType.Prime : JobType.IO;
                int priority = rng.Next(1, 6);

                string payload = type == JobType.Prime
                    ? $"numbers:{rng.Next(1000, 50000)},threads:{rng.Next(1, 5)}"
                    : $"delay:{rng.Next(100, 2500)}";

                var job = new Job(type, payload, priority);

                var handle = system.Submit(job);
                if (handle != null)
                {
                    Console.WriteLine($"[PRODUCER-{threadId}] Submit {type} P={priority} Id={job.Id}");

                    
                    _ = handle.Result.ContinueWith(t =>
                    {
                        if (t.IsCompletedSuccessfully)
                            Console.WriteLine($"[RESULT] {job.Id} => {t.Result}");
                        else if (t.IsFaulted)
                            Console.WriteLine($"[FAIL] {job.Id} => {t.Exception?.InnerException?.Message}");
                    }, TaskScheduler.Default);
                }
                else
                {
                    Console.WriteLine($"[PRODUCER-{threadId}] Red je pun, posao odbijen.");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PRODUCER-{threadId}] Greška: {ex.Message}");
            }
        }

        Console.WriteLine($"[PRODUCER-{threadId}] Zatvoren.");
    })
    {
        IsBackground = true,
        Name = $"Producer-{threadId}"
    };

    producerThreads.Add(t);
    t.Start();
}

Console.WriteLine("\n[MAIN] Cekam na inicijalne poslove...");
await Task.WhenAll(initialHandles
    .Select(h => h.Result.ContinueWith(_ => Task.CompletedTask))
    .ToArray());
Console.WriteLine("[MAIN] Inicijalni poslovi zavrseni.\n");

var topJobs = system.GetTopJobs(5);
Console.WriteLine($"[INFO] Top {topJobs.Count()} posla u redu po prioritetu:");
foreach (var j in topJobs)
    Console.WriteLine($"  {j.Type} P={j.Priority} Id={j.Id}");


Console.WriteLine("\n[MAIN] Sistem radi. Pritisni Enter za zaustavljanje...");
Console.ReadLine();

cts.Cancel();
Console.WriteLine("[MAIN] Zatvaram sistem...");
