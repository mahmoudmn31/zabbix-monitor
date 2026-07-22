using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ZabbixMonitor
{
    public static class SMSHelper
    {
        private static string _smsApiKey = "";
        private static string _smsApiUrl = "";
        private static string _highSeverityTemplateId = "";
        private static List<string> _adminMobiles = new List<string>();
        private static int _repeatCount = 1;

        public static void Initialize(
            string apiKey,
            string apiUrl,
            string templateId,
            List<string> adminMobiles,
            int repeatCount)
        {
            _smsApiKey = apiKey;
            _smsApiUrl = apiUrl;
            _highSeverityTemplateId = templateId;
            _adminMobiles = adminMobiles ?? new List<string>();
            _repeatCount = repeatCount;
        }

        public static async Task<bool> SendHighSeverityAlertsAsync(List<string> hostNames)
        {
            if (string.IsNullOrEmpty(_smsApiKey) || _adminMobiles.Count == 0)
            {
                Console.WriteLine("   ⚠️ SMSHelper is not configured.");
                return false;
            }

            if (hostNames == null || hostNames.Count == 0)
            {
                Console.WriteLine("   ⚠️ Host list is empty.");
                return false;
            }

            string hostsList = string.Join(", ", hostNames.Distinct());
            
            int totalSent = 0;
            int totalFailed = 0;

            foreach (var mobile in _adminMobiles)
            {
                for (int i = 1; i <= _repeatCount; i++)
                {
                    try
                    {
                        using var httpClient = new HttpClient();
                        httpClient.DefaultRequestHeaders.Add("x-api-key", _smsApiKey);
                        httpClient.Timeout = TimeSpan.FromSeconds(15);

                        var payload = new
                        {
                            mobile = mobile,
                            templateId = _highSeverityTemplateId,
                            parameters = new[]
                            {
                                new { name = "PROBLEM", value = hostsList }
                            }
                        };

                        var jsonPayload = JsonSerializer.Serialize(payload);
                        var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                        var response = await httpClient.PostAsync(_smsApiUrl, content);

                        if (response.IsSuccessStatusCode)
                        {
                            totalSent++;
                        }
                        else
                        {
                            totalFailed++;
                            string responseBody = await response.Content.ReadAsStringAsync();
                            Console.WriteLine($"   ❌ Panel error for {mobile} (attempt {i}): {response.StatusCode}");
                        }

                        await Task.Delay(500);
                    }
                    catch (Exception ex)
                    {
                        totalFailed++;
                        Console.WriteLine($"   ❌ Network error for {mobile} (attempt {i}): {ex.Message}");
                    }
                }
            }

            Console.WriteLine($"   📊 Final result: {totalSent} sent | {totalFailed} failed");
            Console.WriteLine($"   📋 Hosts notified (HIGH/Disaster): {hostsList}");
            return totalSent > 0;
        }
    }
}