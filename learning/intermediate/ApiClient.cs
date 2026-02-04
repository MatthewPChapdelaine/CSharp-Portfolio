// Compile: csc /out:ApiClient.exe ApiClient.cs
// Run: ./ApiClient.exe
// Or with dotnet: dotnet run ApiClient.cs
// Note: Requires System.Net.Http (included in .NET Core/.NET 5+)

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;

namespace IntermediateCSharp
{
    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public int StatusCode { get; set; }
        public T Data { get; set; }
        public string RawResponse { get; set; }
        public string Error { get; set; }
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
    }

    public class ApiClientConfig
    {
        public string BaseUrl { get; set; }
        public Dictionary<string, string> DefaultHeaders { get; set; } = new Dictionary<string, string>();
        public int TimeoutSeconds { get; set; } = 30;
        public string BearerToken { get; set; }
        public string BasicAuthUsername { get; set; }
        public string BasicAuthPassword { get; set; }
    }

    public class RestApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly ApiClientConfig _config;

        public RestApiClient(ApiClientConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _httpClient = new HttpClient
            {
                BaseAddress = string.IsNullOrEmpty(_config.BaseUrl) ? null : new Uri(_config.BaseUrl),
                Timeout = TimeSpan.FromSeconds(_config.TimeoutSeconds)
            };

            SetupHeaders();
        }

        private void SetupHeaders()
        {
            _httpClient.DefaultRequestHeaders.Clear();

            foreach (var header in _config.DefaultHeaders)
            {
                _httpClient.DefaultRequestHeaders.Add(header.Key, header.Value);
            }

            if (!string.IsNullOrEmpty(_config.BearerToken))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", _config.BearerToken);
            }
            else if (!string.IsNullOrEmpty(_config.BasicAuthUsername))
            {
                var credentials = Convert.ToBase64String(
                    Encoding.ASCII.GetBytes($"{_config.BasicAuthUsername}:{_config.BasicAuthPassword}"));
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Basic", credentials);
            }
        }

        // GET Request
        public async Task<ApiResponse<T>> GetAsync<T>(string endpoint, Dictionary<string, string> queryParams = null)
        {
            try
            {
                var url = BuildUrl(endpoint, queryParams);
                var response = await _httpClient.GetAsync(url);
                return await ProcessResponse<T>(response);
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<T>(ex);
            }
        }

        // POST Request
        public async Task<ApiResponse<T>> PostAsync<T>(string endpoint, object data)
        {
            try
            {
                var content = CreateJsonContent(data);
                var response = await _httpClient.PostAsync(endpoint, content);
                return await ProcessResponse<T>(response);
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<T>(ex);
            }
        }

        // PUT Request
        public async Task<ApiResponse<T>> PutAsync<T>(string endpoint, object data)
        {
            try
            {
                var content = CreateJsonContent(data);
                var response = await _httpClient.PutAsync(endpoint, content);
                return await ProcessResponse<T>(response);
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<T>(ex);
            }
        }

        // PATCH Request
        public async Task<ApiResponse<T>> PatchAsync<T>(string endpoint, object data)
        {
            try
            {
                var content = CreateJsonContent(data);
                var request = new HttpRequestMessage(new HttpMethod("PATCH"), endpoint)
                {
                    Content = content
                };
                var response = await _httpClient.SendAsync(request);
                return await ProcessResponse<T>(response);
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<T>(ex);
            }
        }

        // DELETE Request
        public async Task<ApiResponse<T>> DeleteAsync<T>(string endpoint)
        {
            try
            {
                var response = await _httpClient.DeleteAsync(endpoint);
                return await ProcessResponse<T>(response);
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<T>(ex);
            }
        }

        // HEAD Request
        public async Task<ApiResponse<string>> HeadAsync(string endpoint)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Head, endpoint);
                var response = await _httpClient.SendAsync(request);
                
                return new ApiResponse<string>
                {
                    Success = response.IsSuccessStatusCode,
                    StatusCode = (int)response.StatusCode,
                    Headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value)),
                    Data = null
                };
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<string>(ex);
            }
        }

        // OPTIONS Request
        public async Task<ApiResponse<string>> OptionsAsync(string endpoint)
        {
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Options, endpoint);
                var response = await _httpClient.SendAsync(request);
                
                return new ApiResponse<string>
                {
                    Success = response.IsSuccessStatusCode,
                    StatusCode = (int)response.StatusCode,
                    Headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value)),
                    Data = response.Headers.Allow != null ? string.Join(", ", response.Headers.Allow) : null
                };
            }
            catch (Exception ex)
            {
                return CreateErrorResponse<string>(ex);
            }
        }

        private async Task<ApiResponse<T>> ProcessResponse<T>(HttpResponseMessage response)
        {
            var rawResponse = await response.Content.ReadAsStringAsync();
            var apiResponse = new ApiResponse<T>
            {
                Success = response.IsSuccessStatusCode,
                StatusCode = (int)response.StatusCode,
                RawResponse = rawResponse,
                Headers = response.Headers.ToDictionary(h => h.Key, h => string.Join(", ", h.Value))
            };

            if (response.IsSuccessStatusCode)
            {
                try
                {
                    if (typeof(T) == typeof(string))
                    {
                        apiResponse.Data = (T)(object)rawResponse;
                    }
                    else if (!string.IsNullOrWhiteSpace(rawResponse))
                    {
                        apiResponse.Data = JsonSerializer.Deserialize<T>(rawResponse,
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    }
                }
                catch (JsonException ex)
                {
                    apiResponse.Success = false;
                    apiResponse.Error = $"JSON parsing error: {ex.Message}";
                }
            }
            else
            {
                apiResponse.Error = $"HTTP {response.StatusCode}: {response.ReasonPhrase}";
            }

            return apiResponse;
        }

        private StringContent CreateJsonContent(object data)
        {
            var json = JsonSerializer.Serialize(data);
            return new StringContent(json, Encoding.UTF8, "application/json");
        }

        private string BuildUrl(string endpoint, Dictionary<string, string> queryParams)
        {
            if (queryParams == null || !queryParams.Any())
                return endpoint;

            var queryString = string.Join("&", queryParams.Select(kvp =>
                $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));

            return $"{endpoint}?{queryString}";
        }

        private ApiResponse<T> CreateErrorResponse<T>(Exception ex)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Error = ex.Message,
                StatusCode = 0
            };
        }

        public void Dispose()
        {
            _httpClient?.Dispose();
        }
    }

    // Example API Models
    public class Post
    {
        public int UserId { get; set; }
        public int Id { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
    }

    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
    }

    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("=== REST API Client Demo ===\n");

            // Using JSONPlaceholder - a free fake REST API for testing
            var config = new ApiClientConfig
            {
                BaseUrl = "https://jsonplaceholder.typicode.com",
                DefaultHeaders = new Dictionary<string, string>
                {
                    { "User-Agent", "CSharp-ApiClient/1.0" }
                },
                TimeoutSeconds = 30
            };

            using (var client = new RestApiClient(config))
            {
                // Test 1: GET Request
                Console.WriteLine("1. GET Request - Fetch all posts:");
                var postsResponse = await client.GetAsync<List<Post>>("/posts");
                
                if (postsResponse.Success)
                {
                    Console.WriteLine($"   Status: {postsResponse.StatusCode}");
                    Console.WriteLine($"   Fetched {postsResponse.Data.Count} posts");
                    Console.WriteLine("\n   First 3 posts:");
                    foreach (var post in postsResponse.Data.Take(3))
                    {
                        Console.WriteLine($"     [{post.Id}] {post.Title}");
                    }
                }
                else
                {
                    Console.WriteLine($"   Error: {postsResponse.Error}");
                }

                // Test 2: GET Request with ID
                Console.WriteLine("\n2. GET Request - Fetch single post:");
                var postResponse = await client.GetAsync<Post>("/posts/1");
                
                if (postResponse.Success)
                {
                    var post = postResponse.Data;
                    Console.WriteLine($"   Status: {postResponse.StatusCode}");
                    Console.WriteLine($"   Title: {post.Title}");
                    Console.WriteLine($"   Body: {post.Body.Substring(0, Math.Min(50, post.Body.Length))}...");
                }

                // Test 3: GET Request with Query Parameters
                Console.WriteLine("\n3. GET Request with Query Parameters:");
                var queryParams = new Dictionary<string, string>
                {
                    { "userId", "1" }
                };
                var userPostsResponse = await client.GetAsync<List<Post>>("/posts", queryParams);
                
                if (userPostsResponse.Success)
                {
                    Console.WriteLine($"   Found {userPostsResponse.Data.Count} posts for userId=1");
                    foreach (var post in userPostsResponse.Data.Take(3))
                    {
                        Console.WriteLine($"     - {post.Title}");
                    }
                }

                // Test 4: POST Request
                Console.WriteLine("\n4. POST Request - Create new post:");
                var newPost = new Post
                {
                    UserId = 1,
                    Title = "Test Post from C# API Client",
                    Body = "This is a test post created using the REST API client."
                };
                
                var createResponse = await client.PostAsync<Post>("/posts", newPost);
                
                if (createResponse.Success)
                {
                    Console.WriteLine($"   Status: {createResponse.StatusCode}");
                    Console.WriteLine($"   Created post ID: {createResponse.Data.Id}");
                    Console.WriteLine($"   Title: {createResponse.Data.Title}");
                }

                // Test 5: PUT Request
                Console.WriteLine("\n5. PUT Request - Update post:");
                var updatePost = new Post
                {
                    Id = 1,
                    UserId = 1,
                    Title = "Updated Title",
                    Body = "Updated body content"
                };
                
                var updateResponse = await client.PutAsync<Post>("/posts/1", updatePost);
                
                if (updateResponse.Success)
                {
                    Console.WriteLine($"   Status: {updateResponse.StatusCode}");
                    Console.WriteLine($"   Updated title: {updateResponse.Data.Title}");
                }

                // Test 6: PATCH Request
                Console.WriteLine("\n6. PATCH Request - Partial update:");
                var patchData = new { Title = "Partially Updated Title" };
                var patchResponse = await client.PatchAsync<Post>("/posts/1", patchData);
                
                if (patchResponse.Success)
                {
                    Console.WriteLine($"   Status: {patchResponse.StatusCode}");
                    Console.WriteLine($"   Updated title: {patchResponse.Data.Title}");
                }

                // Test 7: DELETE Request
                Console.WriteLine("\n7. DELETE Request - Delete post:");
                var deleteResponse = await client.DeleteAsync<object>("/posts/1");
                
                if (deleteResponse.Success)
                {
                    Console.WriteLine($"   Status: {deleteResponse.StatusCode}");
                    Console.WriteLine($"   Post deleted successfully");
                }

                // Test 8: HEAD Request
                Console.WriteLine("\n8. HEAD Request - Check resource existence:");
                var headResponse = await client.HeadAsync("/posts/1");
                
                if (headResponse.Success)
                {
                    Console.WriteLine($"   Status: {headResponse.StatusCode}");
                    Console.WriteLine($"   Resource exists");
                    Console.WriteLine($"   Headers: {headResponse.Headers.Count}");
                }

                // Test 9: Error Handling
                Console.WriteLine("\n9. Error Handling - Invalid endpoint:");
                var errorResponse = await client.GetAsync<Post>("/invalid-endpoint");
                
                Console.WriteLine($"   Success: {errorResponse.Success}");
                Console.WriteLine($"   Status: {errorResponse.StatusCode}");
                Console.WriteLine($"   Error: {errorResponse.Error}");

                // Test 10: Multiple concurrent requests
                Console.WriteLine("\n10. Concurrent Requests:");
                var tasks = new[]
                {
                    client.GetAsync<User>("/users/1"),
                    client.GetAsync<User>("/users/2"),
                    client.GetAsync<User>("/users/3")
                };
                
                var responses = await Task.WhenAll(tasks);
                Console.WriteLine($"   Completed {responses.Length} concurrent requests");
                foreach (var response in responses)
                {
                    if (response.Success)
                    {
                        Console.WriteLine($"     - {response.Data.Name} ({response.Data.Email})");
                    }
                }

                // Test 11: Response Headers
                Console.WriteLine("\n11. Inspecting Response Headers:");
                var headerResponse = await client.GetAsync<Post>("/posts/1");
                
                if (headerResponse.Success && headerResponse.Headers.Any())
                {
                    Console.WriteLine("   Important headers:");
                    var importantHeaders = new[] { "Content-Type", "Date", "Server" };
                    foreach (var header in importantHeaders)
                    {
                        if (headerResponse.Headers.ContainsKey(header))
                        {
                            Console.WriteLine($"     {header}: {headerResponse.Headers[header]}");
                        }
                    }
                }
            }

            Console.WriteLine("\n=== Demo Complete ===");
        }
    }
}
