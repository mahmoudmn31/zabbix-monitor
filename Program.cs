using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace ZabbixMonitor
{
    public class Program
    {
        static string zabbixUrl = "";
        static string zabbixUsername = "";
        static string zabbixPassword = "";
        static int loopIntervalMinutes = 15;
        static int problemHistoryDays = 3;
        static int maxProblemsToFetch = 100;
        static int reminderIntervalMinutes = 60;

        static Dictionary<string, DateTime> lastNotificationTime = new Dictionary<string, DateTime>();

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // ✅ بررسی و ساخت فایل تنظیمات در صورت نیاز
            EnsureConfigurationFileExists();

            LoadConfiguration();

            // ✅ مقداردهی اولیه Logger
            Logger.Initialize();

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            Console.WriteLine("🚀 Zabbix Monitor Service started.");
            Console.WriteLine($"⏱️ Check interval: every {loopIntervalMinutes} minutes");
            Console.WriteLine($"🔔 SMS reminder interval: every {reminderIntervalMinutes} minutes");
            Console.WriteLine($"📅 Time range: last {problemHistoryDays} days");
            Console.WriteLine("🛑 Press Ctrl+C to stop the service.\n");

            while (!cts.IsCancellationRequested)
            {
                try
                {
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ▶️ Starting monitoring cycle...");
                    await RunMonitoringCycleAsync();
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"❌ Error in cycle: {ex.Message}");
                    Console.ResetColor();
                }

                Console.WriteLine($"\n⏳ Waiting for {loopIntervalMinutes} minutes... (Press Ctrl+C to exit)");
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(loopIntervalMinutes), cts.Token);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }

            Console.WriteLine("\n🛑 Zabbix Monitor Service stopped gracefully.");
        }

        static void EnsureConfigurationFileExists()
        {
            string configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");

            if (!File.Exists(configPath))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("⚠️ Configuration file 'appsettings.json' not found.");
                Console.WriteLine("📝 Let's create it now...\n");
                Console.ResetColor();

                CreateConfigurationFile(configPath);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("✅ Configuration file created successfully!\n");
                Console.ResetColor();
            }
        }

        static void CreateConfigurationFile(string configPath)
        {
            // Zabbix Settings
            Console.WriteLine("═══════════════════════════════════════");
            Console.WriteLine("📡 ZABBIX CONFIGURATION");
            Console.WriteLine("═══════════════════════════════════════");

            Console.Write("Zabbix API URL (e.g., https://zabbix.local/api_jsonrpc.php): ");
            string zabbixUrlInput = Console.ReadLine() ?? "https://zabbix.local/api_jsonrpc.php";

            Console.Write("Zabbix Username (default: Admin): ");
            string zabbixUsernameInput = Console.ReadLine() ?? "";
            if (string.IsNullOrWhiteSpace(zabbixUsernameInput)) zabbixUsernameInput = "Admin";

            Console.Write("Zabbix Password: ");
            string zabbixPasswordInput = ReadPassword() ?? "";
            Console.WriteLine();

            // SMS Settings
            Console.WriteLine("\n═══════════════════════════════════════");
            Console.WriteLine("📱 SMS CONFIGURATION");
            Console.WriteLine("═══════════════════════════════════════");

            Console.Write("SMS API Key: ");
            string smsApiKey = Console.ReadLine() ?? "";

            Console.Write("SMS API URL (default: https://api.sms.ir/v1/send/verify): ");
            string smsApiUrl = Console.ReadLine() ?? "";
            if (string.IsNullOrWhiteSpace(smsApiUrl)) smsApiUrl = "https://api.sms.ir/v1/send/verify";

            Console.Write("SMS Template ID for High Severity: ");
            string smsTemplateId = Console.ReadLine() ?? "";

            Console.Write("How many admin mobile numbers do you want to add? (default: 1): ");
            int adminCount = int.TryParse(Console.ReadLine(), out int count) ? count : 1;

            var adminMobiles = new List<string>();
            for (int i = 1; i <= adminCount; i++)
            {
                Console.Write($"Admin {i} mobile number (e.g., 09123456789): ");
                string mobile = Console.ReadLine() ?? "";
                if (!string.IsNullOrWhiteSpace(mobile))
                {
                    adminMobiles.Add(mobile);
                }
            }

            Console.Write("SMS Repeat Count per admin (default: 1): ");
            int repeatCount = int.TryParse(Console.ReadLine(), out int rep) ? rep : 1;

            Console.Write("SMS Reminder Interval in minutes (default: 60): ");
            int reminderInterval = int.TryParse(Console.ReadLine(), out int rem) ? rem : 60;

            // Monitoring Settings
            Console.WriteLine("\n═══════════════════════════════════════");
            Console.WriteLine("🔍 MONITORING CONFIGURATION");
            Console.WriteLine("═══════════════════════════════════════");

            Console.Write("Check interval in minutes (default: 15): ");
            int loopInterval = int.TryParse(Console.ReadLine(), out int loop) ? loop : 15;

            Console.Write("Problem history days (default: 3): ");
            int historyDays = int.TryParse(Console.ReadLine(), out int hist) ? hist : 3;

            Console.Write("Max problems to fetch (default: 100): ");
            int maxProblems = int.TryParse(Console.ReadLine(), out int max) ? max : 100;

            // Build JSON
            var config = new
            {
                Zabbix = new
                {
                    Url = zabbixUrlInput,
                    Username = zabbixUsernameInput,
                    Password = zabbixPasswordInput
                },
                SMS = new
                {
                    ApiKey = smsApiKey,
                    ApiUrl = smsApiUrl,
                    HighSeverityTemplateId = smsTemplateId,
                    AdminMobiles = adminMobiles,
                    RepeatCount = repeatCount,
                    ReminderIntervalMinutes = reminderInterval
                },
                Monitoring = new
                {
                    LoopIntervalMinutes = loopInterval,
                    ProblemHistoryDays = historyDays,
                    MaxProblemsToFetch = maxProblems
                }
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(config, options);
            File.WriteAllText(configPath, json);
        }

        static string ReadPassword()
        {
            var password = new System.Text.StringBuilder();
            ConsoleKey key;
            do
            {
                var keyInfo = Console.ReadKey(intercept: true);
                key = keyInfo.Key;

                if (key == ConsoleKey.Backspace && password.Length > 0)
                {
                    password.Remove(password.Length - 1, 1);
                    Console.Write("\b \b");
                }
                else if (!char.IsControl(keyInfo.KeyChar))
                {
                    password.Append(keyInfo.KeyChar);
                    Console.Write("*");
                }
            } while (key != ConsoleKey.Enter);

            return password.ToString();
        }

        static void LoadConfiguration()
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            zabbixUrl = configuration["Zabbix:Url"] ?? throw new Exception("Zabbix:Url is not defined.");
            zabbixUsername = configuration["Zabbix:Username"] ?? "Admin";
            zabbixPassword = configuration["Zabbix:Password"] ?? "zabbix";

            var smsApiKey = configuration["SMS:ApiKey"] ?? "";
            var smsApiUrl = configuration["SMS:ApiUrl"] ?? "";
            var smsTemplateId = configuration["SMS:HighSeverityTemplateId"] ?? "";
            var smsRepeatCount = int.Parse(configuration["SMS:RepeatCount"] ?? "1");
            reminderIntervalMinutes = int.Parse(configuration["SMS:ReminderIntervalMinutes"] ?? "60");

            var adminMobiles = new List<string>();
            var mobilesSection = configuration.GetSection("SMS:AdminMobiles");
            foreach (var mobile in mobilesSection.GetChildren())
            {
                adminMobiles.Add(mobile.Value ?? "");
            }

            SMSHelper.Initialize(smsApiKey, smsApiUrl, smsTemplateId, adminMobiles, smsRepeatCount);

            loopIntervalMinutes = int.Parse(configuration["Monitoring:LoopIntervalMinutes"] ?? "15");
            problemHistoryDays = int.Parse(configuration["Monitoring:ProblemHistoryDays"] ?? "3");
            maxProblemsToFetch = int.Parse(configuration["Monitoring:MaxProblemsToFetch"] ?? "100");

            Console.WriteLine("✅ Settings loaded from appsettings.json.\n");
        }

        public static void InitializeForGui()
        {
            LoadConfiguration();
            Logger.Initialize();
        }

        public sealed record Alarm(string EventId, string TriggerId, string Host, string Name, string Severity, string Time);
        public static event Action<IReadOnlyList<Alarm>>? AlarmsUpdated;

        public static async Task RunMonitoringCycleAsync()
        {
            var handler = new HttpClientHandler();
            handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;

            using HttpClient client = new HttpClient(handler);

            var loginRequest = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "user.login",
                ["params"] = new JsonObject
                {
                    ["username"] = zabbixUsername,
                    ["password"] = zabbixPassword
                },
                ["id"] = 1
            };

            string token = await SendZabbixRequest(client, zabbixUrl, loginRequest, isLogin: true);
            if (string.IsNullOrEmpty(token)) throw new Exception("Failed to obtain authentication token.");

            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            long historyTimestamp = DateTimeOffset.UtcNow.AddDays(-problemHistoryDays).ToUnixTimeSeconds();

            var problemRequest = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "problem.get",
                ["params"] = new JsonObject
                {
                    ["output"] = new JsonArray("eventid", "name", "severity", "clock", "objectid"),
                    ["severities"] = new JsonArray(2, 4, 5),
                    ["acknowledged"] = false,
                    ["suppressed"] = false,
                    ["time_from"] = historyTimestamp,
                    ["sortfield"] = "eventid",
                    ["sortorder"] = "DESC",
                    ["limit"] = maxProblemsToFetch
                },
                ["id"] = 2
            };

            string problemsJson = await SendZabbixRequest(client, zabbixUrl, problemRequest);
            var problems = JsonNode.Parse(problemsJson)?.AsArray();

            if (problems == null || problems.Count == 0)
            {
                AlarmsUpdated?.Invoke(Array.Empty<Alarm>());
                lastNotificationTime.Clear();
                Console.WriteLine("No active problems found.");
                return;
            }

            var triggerIds = problems.Select(p => p?["objectid"]?.ToString()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            var triggerIdsArray = new JsonArray();
            foreach (var id in triggerIds) triggerIdsArray.Add(id);

            var triggerRequest = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = "trigger.get",
                ["params"] = new JsonObject
                {
                    ["triggerids"] = triggerIdsArray,
                    ["output"] = new JsonArray("triggerid"),
                    ["selectHosts"] = new JsonArray("host")
                },
                ["id"] = 3
            };

            string triggersJson = await SendZabbixRequest(client, zabbixUrl, triggerRequest);
            var triggersResult = JsonNode.Parse(triggersJson)?.AsArray();

            var hostMap = new Dictionary<string, string>();
            if (triggersResult != null)
            {
                foreach (var t in triggersResult)
                {
                    string tid = t?["triggerid"]?.ToString() ?? "";
                    var hosts = t?["hosts"]?.AsArray();
                    if (hosts != null && hosts.Count > 0)
                    {
                        hostMap[tid] = hosts[0]?["host"]?.ToString() ?? "Unknown";
                    }
                }
            }

            await ProcessAndNotifyAsync(problems, hostMap);
        }

        static async Task ProcessAndNotifyAsync(JsonArray problems, Dictionary<string, string> hostMap)
        {
            Console.WriteLine($"{"Time",-12} {"Severity",-10} {"Host",-20} {"Problem"}");
            Console.WriteLine(new string('-', 80));

            var alarms = new List<Alarm>();
            int criticalSeverityCount = 0;
            var criticalSeverityHosts = new HashSet<string>();
            var currentEventIds = new HashSet<string>();

            foreach (var p in problems)
            {
                string eventId = p?["eventid"]?.ToString() ?? "";
                currentEventIds.Add(eventId);

                string name = p?["name"]?.ToString() ?? "Unknown";
                string severity = p?["severity"]?.ToString() ?? "0";
                string clock = p?["clock"]?.ToString() ?? "0";
                string objectId = p?["objectid"]?.ToString() ?? "";
                string hostName = hostMap.ContainsKey(objectId) ? hostMap[objectId] : "Unknown";

                DateTimeOffset date = DateTimeOffset.FromUnixTimeSeconds(long.Parse(clock));
                string readableTime = date.LocalDateTime.ToString("HH:mm:ss");
                string fullTimestamp = date.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");

                string levelLabel = severity switch
                {
                    "2" => "WARNING",
                    "4" => "HIGH",
                    "5" => "DISASTER",
                    _ => $"Level {severity}"
                };

                if (severity == "5")
                {
                    Console.BackgroundColor = ConsoleColor.DarkRed;
                    Console.ForegroundColor = ConsoleColor.White;
                    criticalSeverityCount++;
                }
                else if (severity == "4")
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    criticalSeverityCount++;
                }
                else if (severity == "2")
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.White;
                }

                Console.WriteLine($"{readableTime,-12} {levelLabel,-10} {hostName,-20} {name}");
                Console.ResetColor();

                // ✅ نوشتن لاگ برای هر مشکل
                Logger.Log(eventId, levelLabel, hostName, name, fullTimestamp);

                alarms.Add(new Alarm(eventId, objectId, hostName, name, levelLabel, fullTimestamp));
                if ((severity == "4" || severity == "5") && AlarmPreferences.IsEnabled(objectId))
                {
                    if (!lastNotificationTime.ContainsKey(eventId) ||
                        (DateTime.Now - lastNotificationTime[eventId]).TotalMinutes >= reminderIntervalMinutes)
                    {
                        criticalSeverityHosts.Add(hostName);
                    }
                }
            }

            AlarmsUpdated?.Invoke(alarms);
            int smsSentCount = 0;
            if (criticalSeverityHosts.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.WriteLine($"\n   📩 Sending SMS reminder for {criticalSeverityHosts.Count} host(s)...");
                Console.ResetColor();

                bool isSent = await SMSHelper.SendHighSeverityAlertsAsync(criticalSeverityHosts.ToList());
                if (isSent)
                {
                    foreach (var p in problems)
                    {
                        string severity = p?["severity"]?.ToString() ?? "0";
                        string eventId = p?["eventid"]?.ToString() ?? "";
                        string objectId = p?["objectid"]?.ToString() ?? "";
                        string hostName = hostMap.ContainsKey(objectId) ? hostMap[objectId] : "Unknown";

                        if ((severity == "4" || severity == "5") && AlarmPreferences.IsEnabled(objectId) && criticalSeverityHosts.Contains(hostName))
                        {
                            lastNotificationTime[eventId] = DateTime.Now;
                        }
                    }
                    smsSentCount = criticalSeverityHosts.Count;
                }
            }

            var expiredEvents = lastNotificationTime.Keys.Where(id => !currentEventIds.Contains(id)).ToList();
            foreach (var id in expiredEvents)
            {
                lastNotificationTime.Remove(id);
            }

            Console.WriteLine(new string('-', 80));
            Console.WriteLine($"📊 Total problems found: {problems.Count}");
            if (criticalSeverityCount > 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"🚨 HIGH/Disaster alerts: {criticalSeverityCount} | SMS sent hosts: {smsSentCount}");
                Console.ResetColor();
            }
            Console.WriteLine();
        }

        static async Task<string> SendZabbixRequest(HttpClient client, string url, JsonObject payload, bool isLogin = false)
        {
            var content = new StringContent(payload.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
            var response = await client.PostAsync(url, content);
            string jsonResponse = await response.Content.ReadAsStringAsync();

            if (!jsonResponse.TrimStart().StartsWith("{"))
                throw new Exception($"Non-JSON response: {jsonResponse.Substring(0, Math.Min(200, jsonResponse.Length))}");

            var resultNode = JsonNode.Parse(jsonResponse);
            if (resultNode?["error"] != null)
                throw new Exception($"Server error: {resultNode["error"]!.ToJsonString()}");

            var result = resultNode?["result"];
            if (result == null) throw new Exception("Empty response received.");

            return isLogin ? result.GetValue<string>() : result.ToJsonString();
        }
    }
}