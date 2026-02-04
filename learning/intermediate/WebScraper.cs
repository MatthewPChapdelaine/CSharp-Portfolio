// Compile: csc /out:WebScraper.exe WebScraper.cs
// Run: ./WebScraper.exe
// Or with dotnet: dotnet run WebScraper.cs
// Note: Requires System.Net.Http (included in .NET Core/.NET 5+)

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace IntermediateCSharp
{
    public class WebScraperConfig
    {
        public int MaxRetries { get; set; } = 3;
        public int RetryDelayMs { get; set; } = 1000;
        public int TimeoutSeconds { get; set; } = 30;
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
    }

    public class ScrapedData
    {
        public string Url { get; set; }
        public string Html { get; set; }
        public string Title { get; set; }
        public List<string> Links { get; set; } = new List<string>();
        public List<string> Images { get; set; } = new List<string>();
        public List<string> Headings { get; set; } = new List<string>();
        public DateTime ScrapedAt { get; set; }
        public bool Success { get; set; }
        public string Error { get; set; }
    }

    public class HtmlParser
    {
        // Simple regex-based HTML parser (for production use a library like HtmlAgilityPack)
        public static string ExtractTitle(string html)
        {
            var match = Regex.Match(html, @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success ? DecodeHtml(match.Groups[1].Value.Trim()) : string.Empty;
        }

        public static List<string> ExtractLinks(string html)
        {
            var links = new List<string>();
            var matches = Regex.Matches(html, @"<a[^>]+href=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
            
            foreach (Match match in matches)
            {
                links.Add(match.Groups[1].Value);
            }
            
            return links.Distinct().ToList();
        }

        public static List<string> ExtractImages(string html)
        {
            var images = new List<string>();
            var matches = Regex.Matches(html, @"<img[^>]+src=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
            
            foreach (Match match in matches)
            {
                images.Add(match.Groups[1].Value);
            }
            
            return images.Distinct().ToList();
        }

        public static List<string> ExtractHeadings(string html)
        {
            var headings = new List<string>();
            
            for (int i = 1; i <= 6; i++)
            {
                var matches = Regex.Matches(html, $@"<h{i}[^>]*>(.*?)</h{i}>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                foreach (Match match in matches)
                {
                    headings.Add(DecodeHtml(StripTags(match.Groups[1].Value.Trim())));
                }
            }
            
            return headings;
        }

        public static string StripTags(string html)
        {
            return Regex.Replace(html, @"<[^>]+>", string.Empty);
        }

        public static string DecodeHtml(string text)
        {
            return text.Replace("&amp;", "&")
                      .Replace("&lt;", "<")
                      .Replace("&gt;", ">")
                      .Replace("&quot;", "\"")
                      .Replace("&#39;", "'")
                      .Replace("&nbsp;", " ");
        }
    }

    public class WebScraper
    {
        private readonly HttpClient _httpClient;
        private readonly WebScraperConfig _config;

        public WebScraper(WebScraperConfig config = null)
        {
            _config = config ?? new WebScraperConfig();
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(_config.TimeoutSeconds)
            };

            // Set default headers
            _httpClient.DefaultRequestHeaders.Add("User-Agent", 
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

            foreach (var header in _config.Headers)
            {
                _httpClient.DefaultRequestHeaders.Add(header.Key, header.Value);
            }
        }

        public async Task<ScrapedData> ScrapeAsync(string url)
        {
            var data = new ScrapedData
            {
                Url = url,
                ScrapedAt = DateTime.UtcNow
            };

            int attempt = 0;
            while (attempt < _config.MaxRetries)
            {
                try
                {
                    attempt++;
                    Console.WriteLine($"Attempting to scrape {url} (attempt {attempt}/{_config.MaxRetries})...");

                    var response = await _httpClient.GetAsync(url);
                    response.EnsureSuccessStatusCode();

                    data.Html = await response.Content.ReadAsStringAsync();
                    data.Title = HtmlParser.ExtractTitle(data.Html);
                    data.Links = HtmlParser.ExtractLinks(data.Html);
                    data.Images = HtmlParser.ExtractImages(data.Html);
                    data.Headings = HtmlParser.ExtractHeadings(data.Html);
                    data.Success = true;

                    Console.WriteLine($"✓ Successfully scraped {url}");
                    return data;
                }
                catch (HttpRequestException ex)
                {
                    data.Error = $"HTTP Error: {ex.Message}";
                    Console.WriteLine($"✗ Attempt {attempt} failed: {ex.Message}");
                }
                catch (TaskCanceledException ex)
                {
                    data.Error = $"Timeout: {ex.Message}";
                    Console.WriteLine($"✗ Attempt {attempt} timed out");
                }
                catch (Exception ex)
                {
                    data.Error = $"Error: {ex.Message}";
                    Console.WriteLine($"✗ Attempt {attempt} failed: {ex.Message}");
                }

                if (attempt < _config.MaxRetries)
                {
                    int delay = _config.RetryDelayMs * attempt; // Exponential backoff
                    Console.WriteLine($"Retrying in {delay}ms...");
                    await Task.Delay(delay);
                }
            }

            data.Success = false;
            return data;
        }

        public ScrapedData Scrape(string url)
        {
            return ScrapeAsync(url).GetAwaiter().GetResult();
        }

        public async Task<List<ScrapedData>> ScrapeManyAsync(List<string> urls, int maxConcurrent = 3)
        {
            var results = new List<ScrapedData>();
            var semaphore = new SemaphoreSlim(maxConcurrent);
            var tasks = new List<Task<ScrapedData>>();

            foreach (var url in urls)
            {
                await semaphore.WaitAsync();
                
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        return await ScrapeAsync(url);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                }));
            }

            results.AddRange(await Task.WhenAll(tasks));
            return results;
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }

    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Web Scraper Demo ===\n");

            var config = new WebScraperConfig
            {
                MaxRetries = 3,
                RetryDelayMs = 500,
                TimeoutSeconds = 10
            };

            using (var scraper = new WebScraper(config))
            {
                // Test 1: Scrape a single URL
                Console.WriteLine("1. Scraping single URL:");
                var result = await scraper.ScrapeAsync("https://example.com");
                
                if (result.Success)
                {
                    Console.WriteLine($"\n  URL: {result.Url}");
                    Console.WriteLine($"  Title: {result.Title}");
                    Console.WriteLine($"  Links found: {result.Links.Count}");
                    Console.WriteLine($"  Images found: {result.Images.Count}");
                    Console.WriteLine($"  Headings found: {result.Headings.Count}");
                    Console.WriteLine($"  Scraped at: {result.ScrapedAt:yyyy-MM-dd HH:mm:ss}");
                    
                    if (result.Links.Any())
                    {
                        Console.WriteLine("\n  First 5 links:");
                        foreach (var link in result.Links.Take(5))
                        {
                            Console.WriteLine($"    - {link}");
                        }
                    }

                    if (result.Headings.Any())
                    {
                        Console.WriteLine("\n  Headings:");
                        foreach (var heading in result.Headings.Take(5))
                        {
                            Console.WriteLine($"    - {heading}");
                        }
                    }
                }
                else
                {
                    Console.WriteLine($"  Failed: {result.Error}");
                }

                // Test 2: Scrape multiple URLs concurrently
                Console.WriteLine("\n\n2. Scraping multiple URLs concurrently:");
                var urls = new List<string>
                {
                    "https://example.com",
                    "https://example.org",
                    "https://example.net"
                };

                var results = await scraper.ScrapeManyAsync(urls, maxConcurrent: 2);
                
                Console.WriteLine("\nResults summary:");
                foreach (var r in results)
                {
                    Console.WriteLine($"  {r.Url}: {(r.Success ? "✓" : "✗")} - " +
                                    $"{(r.Success ? $"{r.Links.Count} links" : r.Error)}");
                }

                // Test 3: Demonstrate retry mechanism
                Console.WriteLine("\n\n3. Testing retry mechanism with invalid URL:");
                var invalidResult = await scraper.ScrapeAsync("https://this-domain-definitely-does-not-exist-12345.com");
                Console.WriteLine($"  Result: {(invalidResult.Success ? "Success" : "Failed as expected")}");
                Console.WriteLine($"  Error: {invalidResult.Error}");

                // Test 4: Parse HTML content
                Console.WriteLine("\n\n4. Testing HTML parsing:");
                string sampleHtml = @"
                    <html>
                        <head><title>Sample Page</title></head>
                        <body>
                            <h1>Welcome</h1>
                            <h2>About Us</h2>
                            <p>This is a <a href='/page1'>link</a> and another <a href='/page2'>link</a>.</p>
                            <img src='image1.jpg' />
                            <img src='image2.png' />
                        </body>
                    </html>
                ";
                
                Console.WriteLine($"  Title: {HtmlParser.ExtractTitle(sampleHtml)}");
                Console.WriteLine($"  Links: {string.Join(", ", HtmlParser.ExtractLinks(sampleHtml))}");
                Console.WriteLine($"  Images: {string.Join(", ", HtmlParser.ExtractImages(sampleHtml))}");
                Console.WriteLine($"  Headings: {string.Join(", ", HtmlParser.ExtractHeadings(sampleHtml))}");
            }

            Console.WriteLine("\n=== Demo Complete ===");
        }
    }
}
