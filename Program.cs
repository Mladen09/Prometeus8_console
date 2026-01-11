using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Diagnostics;

internal class Program
{
    private static readonly string ApiToken =
    Environment.GetEnvironmentVariable("CODEWARS_TOKEN")
    ?? throw new Exception("API token missing");

    private static readonly HttpClient client = new HttpClient();

    static async Task Main()
    {
        var stopwatch = Stopwatch.StartNew(); // таймер
        string line = new string('=', 150);
        client.DefaultRequestHeaders.Add("X-Token", ApiToken);

        for (int level = 1; level <= 5; level++)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            await TypeWriteCenteredWithPadding(line);
            await TypeWriteCenteredWithPadding($"=> | LEVEL {level} | <=");
            await TypeWriteCenteredWithPadding(line);
            Console.WriteLine();
            Console.ResetColor();
            await Task.Delay(200);

            var map = await GetMap(level);
            Console.WriteLine();
            await TypeWriteCenteredWithPadding($"Start: {map.StartSystem}");
            Console.WriteLine();
            await TypeWriteCenteredWithPadding($"Systems: {map.GalaxyMap.Count}");
            Console.WriteLine();
            await TypeWriteCenteredWithPadding($"Target: {map.TargetSystem}");
            Console.WriteLine();
            await Task.Delay(150);

            var resultPath = FindPath(map);
            if (resultPath.Path.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                await TypeWriteCenteredWithPadding("No valid path. Skipping level.");
                Console.ResetColor();
                continue;
            }
            int systemCount = resultPath.Path.Count;
            int totalFuel = resultPath.TotalFuel;
            TimeSpan levelTime = stopwatch.Elapsed;
            await TypeWriteCenteredWithPadding($"Path: {string.Join(" -> ", resultPath.Path)}");
            Console.WriteLine();
            await TypeWriteCenteredWithPadding($"Total Systems Visited: {systemCount}");
            Console.WriteLine();
            await TypeWriteCenteredWithPadding($"Fuel: {resultPath.TotalFuel}");
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            await TypeWriteCenteredWithPadding($"Time for Level: {levelTime.TotalSeconds:F2} seconds");
            Console.ResetColor();
            await Task.Delay(150);

            if (level < 5)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                await TypeWriteCenteredWithPadding("Sector Cleared!");
                Console.ResetColor();
                await ShowRank(level); // ефект на ранга
            }
            else
            {
                await ShowRank(level);
                Console.ForegroundColor = ConsoleColor.Cyan;
                await TypeWriteCenteredWithPadding("Mission Completed!");
                Console.ResetColor();
            }


            var result = await PostSolution(resultPath);
            Console.WriteLine(result.Message);
            await Task.Delay(1000); // пауза между нивата
        }

        Console.ForegroundColor = ConsoleColor.Red;
        await TypeWriteCenteredWithPadding(line);
        await TypeWriteCenteredWithPadding("| ALL LEVELS COMPLETED |");
        await TypeWriteCenteredWithPadding(line);
        Console.ResetColor();
        stopwatch.Stop();
        string button = Console.ReadLine();
        Console.WriteLine("\nPress E to exit...");
        if(button == "E")
        {
            Console.ReadLine();
        }
        Console.ReadKey();
    }

    // ================= GET MAP =================
    private static async Task<MapData> GetMap(int level)
    {
        while (true)
        {
            try
            {
                // level на API-то, връща брой системи
                var json = await client.GetStringAsync(
                    $"https://codewars-server.itpg-varna.bg/round2/api/sector-map?level={level}"
                );
                return JsonSerializer.Deserialize<MapData>(json);
            }
            catch
            {
                Console.WriteLine("GET 429 – waiting...");
                await Task.Delay(2000);
            }
        }
    }

    // ================= DIJKSTRA =================
    private static PathResult FindPath(MapData map)
    {
        if (map == null || map.GalaxyMap == null || map.GalaxyMap.Count == 0)
            return new PathResult(new List<string>(), 0);

        var graph = map.GalaxyMap.ToDictionary(s => s.System, s => s.Neighbors);
        var start = map.StartSystem;
        var target = map.TargetSystem;

        var pq = new PriorityQueue<(string node, List<string> path, int cost), int>();
        pq.Enqueue((start, new List<string> { start }, 0), 0);

        var visited = new Dictionary<string, int>();

        while (pq.Count > 0)
        {
            var (current, path, cost) = pq.Dequeue();

            if (visited.ContainsKey(current) && visited[current] <= cost)
                continue;

            visited[current] = cost;

            if (current == target)
                return new PathResult(path, cost);

            if (!graph.ContainsKey(current))
                continue;

            foreach (var neighbor in graph[current])
            {
                var nextNode = neighbor.Name;
                var nextCost = cost + neighbor.FuelCost;
                var newPath = new List<string>(path) { nextNode };
                pq.Enqueue((nextNode, newPath, nextCost), nextCost);
            }
        }

        return new PathResult(new List<string>(), 0);
    }

    // ================= POST SOLUTION =================
    private static async Task<PostResult> PostSolution(PathResult resultPath)
    {
        while (true)
        {
            var body = new
            {
                total_fuel = resultPath.TotalFuel,
                path = resultPath.Path
            };

            var json = JsonSerializer.Serialize(body);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                var response = await client.PostAsync(
                    "https://codewars-server.itpg-varna.bg/round2/api/navigation-solution",
                    content
                );

                if ((int)response.StatusCode == 429)
                {
                    Console.WriteLine("POST 429 – waiting...");
                    await Task.Delay(2000);
                    continue;
                }

                var responseJson = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<PostResult>(responseJson);
            }
            catch
            {
                Console.WriteLine("POST error – retrying...");
                await Task.Delay(2000);
            }
        }
    }
    static async Task ShowRank(int level)
    {
        string rankName = level switch
        {
            1 => "Novice Explorer",
            2 => "Skilled Navigator",
            3 => "Elite Pathfinder",
            4 => "Master Strategist",
            5 => "GALACTIC CHAMPION",
            _ => "Unknown Rank"
        };

        ConsoleColor rankColor = level switch
        {
            1 => ConsoleColor.White,
            2 => ConsoleColor.Yellow,
            3 => ConsoleColor.Red,
            4 => ConsoleColor.DarkYellow,
            5 => ConsoleColor.DarkBlue,
            _ => ConsoleColor.Blue
        };

        Console.ForegroundColor = rankColor;
        await TypeWriteCenteredWithPadding($"### Rank Achieved: {rankName} ###", 25);
        Console.ResetColor();
        Console.WriteLine();
    }
    static async Task TypeWriteCenteredWithPadding(string text, int delayMs = 1, int padding = 4)
    {
        int windowWidth = Console.WindowWidth;
        int maxTextWidth = windowWidth - padding * 2;

        int startIndex = 0;
        while (startIndex < text.Length)
        {
            int length = Math.Min(maxTextWidth, text.Length - startIndex);
            string line = text.Substring(startIndex, length);

            // Центриране
            int leftPadding = Math.Max((windowWidth - line.Length) / 2, 0);

            Console.SetCursorPosition(leftPadding, Console.CursorTop);

            foreach (char c in line)
            {
                Console.Write(c);
                await Task.Delay(delayMs);
            }
            Console.WriteLine();
            startIndex += length;
        }
    }



    // ================= MODELS =================
    public record PathResult(List<string> Path, int TotalFuel);

    public class MapData
    {
        [JsonPropertyName("start_system")]
        public string StartSystem { get; set; }

        [JsonPropertyName("target_system")]
        public string TargetSystem { get; set; }

        [JsonPropertyName("galaxy_map")]
        public List<SystemNode> GalaxyMap { get; set; }
    }

    public class SystemNode
    {
        [JsonPropertyName("system")]
        public string System { get; set; }

        [JsonPropertyName("neighbors")]
        public List<Neighbor> Neighbors { get; set; }
    }

    public class Neighbor
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("fuel_cost")]
        public int FuelCost { get; set; }
    }

    public class PostResult
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; }
    }
}
