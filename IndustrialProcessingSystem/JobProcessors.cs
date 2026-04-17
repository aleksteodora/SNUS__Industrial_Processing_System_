namespace IndustrialProcessingSystem;

public static class JobProcessors
{
    private static readonly Random _rng = new();

    public static Task<int> ProcessPrime(string payload)
    {
        return Task.Run(() =>
        {
            // parse payload
            var parts = payload.Split(',');
            int limit = 1000;
            int threadCount = 1;

            foreach (var part in parts)
            {
                var kv = part.Trim().Split(':');
                if (kv[0].Trim() == "numbers")
                    limit = int.Parse(kv[1].Trim().Replace("_", ""));
                else if (kv[0].Trim() == "threads")
                    threadCount = int.Parse(kv[1].Trim());
            }

            // ogranicavanmo broj na [1,8]
            threadCount = Math.Clamp(threadCount, 1, 8);

            // paralelno izracunavanje prostih brojeva do limita
            int count = 0;
            object lockObj = new();

            var options = new ParallelOptions { MaxDegreeOfParallelism = threadCount };
            Parallel.For(2, limit + 1, options, (n) =>
            {
                if (IsPrime(n))
                    Interlocked.Increment(ref count);
            });

            return count;
        });
    }

    public static Task<int> ProcessIO(string payload)
    {
        return Task.Run(() =>
        {
            // parse payload
            int delayMs = 500;
            var parts = payload.Split(',');
            foreach (var part in parts)
            {
                var kv = part.Trim().Split(':');
                if (kv[0].Trim() == "delay")
                    delayMs = int.Parse(kv[1].Trim().Replace("_", ""));
            }

            Thread.Sleep(delayMs);

            lock (_rng)
                return _rng.Next(0, 101);
        });
    }

    private static bool IsPrime(int n)
    {
        if (n < 2) 
            return false;
        if (n == 2) 
            return true;
        if (n % 2 == 0) 
            return false;
        for (int i = 3; i * i <= n; i += 2)
            if (n % i == 0) 
                return false;
        return true;
    }
}
