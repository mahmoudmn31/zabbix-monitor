using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ZabbixMonitor
{
    public static class Logger
    {
        private static readonly string LogsDirectory = Path.Combine(Directory.GetCurrentDirectory(), "logs");
        private static readonly object LockObject = new object();
        
        // ✅ ذخیره EventID های لاگ شده برای جلوگیری از تکرار
        private static readonly HashSet<string> LoggedEventIds = new HashSet<string>();

        /// <summary>
        /// مقداردهی اولیه - ساخت پوشه logs
        /// </summary>
        public static void Initialize()
        {
            if (!Directory.Exists(LogsDirectory))
            {
                Directory.CreateDirectory(LogsDirectory);
                Console.WriteLine($"📁 Logs directory created: {LogsDirectory}");
            }
        }

        /// <summary>
        /// نوشتن لاگ در فایل مربوط به severity
        /// </summary>
        public static void Log(string eventId, string severity, string hostName, string problemName, string timestamp)
        {
            // ✅ بررسی تکراری نبودن
            if (LoggedEventIds.Contains(eventId))
            {
                return;
            }

            string severityLower = severity.ToLower();
            string logFileName = $"{severityLower}.log";
            string logFilePath = Path.Combine(LogsDirectory, logFileName);

            string logEntry = $"{timestamp} | {severity.ToUpper(),-10} | {hostName,-20} | {problemName}";

            lock (LockObject)
            {
                try
                {
                    File.AppendAllText(logFilePath, logEntry + Environment.NewLine);
                    LoggedEventIds.Add(eventId);
                    
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine($"   📝 Logged to {logFileName}");
                    Console.ResetColor();
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"   ❌ Error writing log: {ex.Message}");
                    Console.ResetColor();
                }
            }
        }

        /// <summary>
        /// پاک کردن لیست EventID های لاگ شده (برای چرخه جدید)
        /// </summary>
        public static void ClearLoggedEvents()
        {
            lock (LockObject)
            {
                LoggedEventIds.Clear();
            }
        }

        /// <summary>
        /// دریافت مسیر پوشه لاگ‌ها
        /// </summary>
        public static string GetLogsDirectory()
        {
            return LogsDirectory;
        }
    }
}