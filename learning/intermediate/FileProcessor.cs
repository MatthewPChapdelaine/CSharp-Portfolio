// Compile: csc /out:FileProcessor.exe FileProcessor.cs
// Run: ./FileProcessor.exe
// Or with dotnet: dotnet run FileProcessor.cs

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IntermediateCSharp
{
    public class CsvRecord
    {
        public Dictionary<string, string> Fields { get; set; } = new Dictionary<string, string>();

        public string Get(string columnName)
        {
            return Fields.ContainsKey(columnName) ? Fields[columnName] : null;
        }

        public T Get<T>(string columnName)
        {
            var value = Get(columnName);
            if (string.IsNullOrEmpty(value))
                return default;

            return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }
    }

    public class CsvParser
    {
        public char Delimiter { get; set; } = ',';
        public bool HasHeader { get; set; } = true;

        public List<CsvRecord> Parse(string filePath)
        {
            var records = new List<CsvRecord>();
            var lines = File.ReadAllLines(filePath);

            if (lines.Length == 0)
                return records;

            string[] headers = null;
            int startIndex = 0;

            if (HasHeader)
            {
                headers = ParseLine(lines[0]);
                startIndex = 1;
            }
            else
            {
                int columnCount = ParseLine(lines[0]).Length;
                headers = Enumerable.Range(0, columnCount).Select(i => $"Column{i}").ToArray();
            }

            for (int i = startIndex; i < lines.Length; i++)
            {
                var values = ParseLine(lines[i]);
                var record = new CsvRecord();

                for (int j = 0; j < Math.Min(headers.Length, values.Length); j++)
                {
                    record.Fields[headers[j]] = values[j];
                }

                records.Add(record);
            }

            return records;
        }

        public void Write(string filePath, List<CsvRecord> records, string[] headers)
        {
            using (var writer = new StreamWriter(filePath))
            {
                if (HasHeader && headers != null)
                {
                    writer.WriteLine(string.Join(Delimiter.ToString(), headers));
                }

                foreach (var record in records)
                {
                    var values = headers.Select(h => EscapeField(record.Get(h) ?? ""));
                    writer.WriteLine(string.Join(Delimiter.ToString(), values));
                }
            }
        }

        private string[] ParseLine(string line)
        {
            var fields = new List<string>();
            var currentField = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == Delimiter && !inQuotes)
                {
                    fields.Add(currentField.ToString());
                    currentField.Clear();
                }
                else
                {
                    currentField.Append(c);
                }
            }

            fields.Add(currentField.ToString());
            return fields.ToArray();
        }

        private string EscapeField(string field)
        {
            if (field.Contains(Delimiter) || field.Contains('"') || field.Contains('\n'))
            {
                return $"\"{field.Replace("\"", "\"\"")}\"";
            }
            return field;
        }
    }

    public class DataStatistics
    {
        public double Mean { get; set; }
        public double Median { get; set; }
        public double Mode { get; set; }
        public double StandardDeviation { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public double Sum { get; set; }
        public int Count { get; set; }
    }

    public class FileProcessor
    {
        public static DataStatistics CalculateStatistics(List<double> values)
        {
            if (values == null || values.Count == 0)
                return null;

            var sorted = values.OrderBy(v => v).ToList();
            var stats = new DataStatistics
            {
                Count = values.Count,
                Min = sorted.First(),
                Max = sorted.Last(),
                Sum = values.Sum(),
                Mean = values.Average()
            };

            // Median
            int mid = sorted.Count / 2;
            stats.Median = sorted.Count % 2 == 0
                ? (sorted[mid - 1] + sorted[mid]) / 2.0
                : sorted[mid];

            // Mode (most frequent value)
            stats.Mode = values.GroupBy(v => v)
                              .OrderByDescending(g => g.Count())
                              .First()
                              .Key;

            // Standard Deviation
            double variance = values.Select(v => Math.Pow(v - stats.Mean, 2)).Sum() / values.Count;
            stats.StandardDeviation = Math.Sqrt(variance);

            return stats;
        }

        public static string GenerateReport(List<CsvRecord> records, string[] numericColumns)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== CSV FILE ANALYSIS REPORT ===");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Total Records: {records.Count}");
            sb.AppendLine();

            foreach (var column in numericColumns)
            {
                var values = records
                    .Select(r => r.Get(column))
                    .Where(v => !string.IsNullOrEmpty(v) && double.TryParse(v, out _))
                    .Select(v => double.Parse(v, CultureInfo.InvariantCulture))
                    .ToList();

                if (values.Any())
                {
                    var stats = CalculateStatistics(values);
                    sb.AppendLine($"Column: {column}");
                    sb.AppendLine($"  Count:      {stats.Count}");
                    sb.AppendLine($"  Mean:       {stats.Mean:F2}");
                    sb.AppendLine($"  Median:     {stats.Median:F2}");
                    sb.AppendLine($"  Mode:       {stats.Mode:F2}");
                    sb.AppendLine($"  Std Dev:    {stats.StandardDeviation:F2}");
                    sb.AppendLine($"  Min:        {stats.Min:F2}");
                    sb.AppendLine($"  Max:        {stats.Max:F2}");
                    sb.AppendLine($"  Sum:        {stats.Sum:F2}");
                    sb.AppendLine();
                }
            }

            return sb.ToString();
        }

        public static List<CsvRecord> FilterRecords(List<CsvRecord> records, Func<CsvRecord, bool> predicate)
        {
            return records.Where(predicate).ToList();
        }

        public static List<CsvRecord> SortRecords(List<CsvRecord> records, string column, bool descending = false)
        {
            var sorted = records.OrderBy(r =>
            {
                var value = r.Get(column);
                if (double.TryParse(value, out double numValue))
                    return numValue;
                return 0.0;
            });

            return descending ? sorted.Reverse().ToList() : sorted.ToList();
        }

        public static Dictionary<string, int> GetValueCounts(List<CsvRecord> records, string column)
        {
            return records
                .Select(r => r.Get(column))
                .Where(v => !string.IsNullOrEmpty(v))
                .GroupBy(v => v)
                .ToDictionary(g => g.Key, g => g.Count());
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== File Processor Demo ===\n");

            // Create sample CSV file
            string csvPath = "sample_data.csv";
            string reportPath = "analysis_report.txt";
            string filteredPath = "filtered_data.csv";

            CreateSampleCsvFile(csvPath);

            // Test 1: Parse CSV
            Console.WriteLine("1. Parsing CSV File:");
            var parser = new CsvParser { Delimiter = ',', HasHeader = true };
            var records = parser.Parse(csvPath);
            Console.WriteLine($"  Loaded {records.Count} records");
            Console.WriteLine($"  Columns: {string.Join(", ", records[0].Fields.Keys)}");

            // Display first 5 records
            Console.WriteLine("\n  First 5 records:");
            foreach (var record in records.Take(5))
            {
                Console.WriteLine($"    {record.Get("Name"),-15} Age: {record.Get("Age"),3} Salary: ${record.Get("Salary"),8} Dept: {record.Get("Department")}");
            }

            // Test 2: Calculate Statistics
            Console.WriteLine("\n2. Calculating Statistics:");
            var ageStats = FileProcessor.CalculateStatistics(
                records.Select(r => r.Get<double>("Age")).ToList());
            
            Console.WriteLine("  Age Statistics:");
            Console.WriteLine($"    Mean:   {ageStats.Mean:F1} years");
            Console.WriteLine($"    Median: {ageStats.Median:F1} years");
            Console.WriteLine($"    Range:  {ageStats.Min:F0} - {ageStats.Max:F0} years");
            Console.WriteLine($"    Std Dev: {ageStats.StandardDeviation:F2}");

            var salaryStats = FileProcessor.CalculateStatistics(
                records.Select(r => r.Get<double>("Salary")).ToList());
            
            Console.WriteLine("\n  Salary Statistics:");
            Console.WriteLine($"    Mean:   ${salaryStats.Mean:F2}");
            Console.WriteLine($"    Median: ${salaryStats.Median:F2}");
            Console.WriteLine($"    Range:  ${salaryStats.Min:F0} - ${salaryStats.Max:F0}");

            // Test 3: Filter Records
            Console.WriteLine("\n3. Filtering Records (Age > 30, Salary > 60000):");
            var filtered = FileProcessor.FilterRecords(records, r =>
                r.Get<int>("Age") > 30 && r.Get<double>("Salary") > 60000);
            
            Console.WriteLine($"  Found {filtered.Count} matching records:");
            foreach (var record in filtered.Take(5))
            {
                Console.WriteLine($"    {record.Get("Name"),-15} Age: {record.Get("Age"),3} Salary: ${record.Get("Salary"),8}");
            }

            // Test 4: Sort Records
            Console.WriteLine("\n4. Sorting Records by Salary (Descending):");
            var sorted = FileProcessor.SortRecords(records, "Salary", descending: true);
            foreach (var record in sorted.Take(5))
            {
                Console.WriteLine($"    {record.Get("Name"),-15} Salary: ${record.Get("Salary"),8}");
            }

            // Test 5: Value Counts
            Console.WriteLine("\n5. Department Distribution:");
            var deptCounts = FileProcessor.GetValueCounts(records, "Department");
            foreach (var dept in deptCounts.OrderByDescending(d => d.Value))
            {
                Console.WriteLine($"    {dept.Key,-15} {dept.Value,3} employees");
            }

            // Test 6: Generate Report
            Console.WriteLine("\n6. Generating Analysis Report:");
            var report = FileProcessor.GenerateReport(records, new[] { "Age", "Salary" });
            File.WriteAllText(reportPath, report);
            Console.WriteLine($"  Report saved to: {reportPath}");
            Console.WriteLine("\n" + report);

            // Test 7: Write Filtered Data
            Console.WriteLine("7. Exporting Filtered Data:");
            parser.Write(filteredPath, filtered, new[] { "Name", "Age", "Salary", "Department" });
            Console.WriteLine($"  Filtered data exported to: {filteredPath}");

            // Test 8: Group By and Aggregate
            Console.WriteLine("\n8. Average Salary by Department:");
            var avgByDept = records
                .GroupBy(r => r.Get("Department"))
                .Select(g => new
                {
                    Department = g.Key,
                    AvgSalary = g.Average(r => r.Get<double>("Salary")),
                    Count = g.Count()
                })
                .OrderByDescending(x => x.AvgSalary);

            foreach (var item in avgByDept)
            {
                Console.WriteLine($"    {item.Department,-15} Avg: ${item.AvgSalary:F2} ({item.Count} employees)");
            }

            Console.WriteLine("\n=== Demo Complete ===");
            Console.WriteLine($"Files created: {csvPath}, {reportPath}, {filteredPath}");
        }

        static void CreateSampleCsvFile(string path)
        {
            var content = new StringBuilder();
            content.AppendLine("Name,Age,Salary,Department");
            
            var random = new Random(42);
            var names = new[] { "John Smith", "Jane Doe", "Bob Johnson", "Alice Williams", "Charlie Brown",
                               "Diana Prince", "Eve Anderson", "Frank Miller", "Grace Lee", "Henry Davis",
                               "Ivy Chen", "Jack Wilson", "Kate Taylor", "Leo Martinez", "Mia Garcia",
                               "Noah Rodriguez", "Olivia Lopez", "Paul Hernandez", "Quinn Moore", "Rita Jackson" };
            var departments = new[] { "Engineering", "Sales", "Marketing", "HR", "Finance" };

            foreach (var name in names)
            {
                int age = random.Next(22, 65);
                int salary = random.Next(40000, 120000);
                string dept = departments[random.Next(departments.Length)];
                content.AppendLine($"{name},{age},{salary},{dept}");
            }

            File.WriteAllText(path, content.ToString());
        }
    }
}
